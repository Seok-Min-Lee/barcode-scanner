using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using ZXing;
using ZXing.Common;

namespace Bameoki.BarcodeScanner
{
    /// <summary>
    /// <see cref="WebCamSource"/>가 연 카메라에서 프레임을 받아 중앙 영역을 잘라내고 ZXing으로 디코딩한 뒤,
    /// 중복을 억제해 <see cref="Detected"/>로 발행한다.
    ///
    /// 어떤 바코드든 그대로 발행한다. ISBN처럼 특정 규격만 걸러내려면 <see cref="BarcodeFilter"/>처럼
    /// 이 이벤트를 구독하는 컴포넌트를 따로 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(WebCamSource))]
    public sealed class BarcodeScannerController : MonoBehaviour
    {
        [Header("인식 영역")]
        [Tooltip("화면 중앙 기준, 인식에 사용할 영역의 가로 비율(0~1)")]
        [Range(0.1f, 1f)]
        [SerializeField] private float scanRegionWidth = 0.85f;
        [Tooltip("화면 중앙 기준, 인식에 사용할 영역의 세로 비율(0~1). 바코드는 가로로 길어서 좁게 잡는 게 유리함")]
        [Range(0.1f, 1f)]
        [SerializeField] private float scanRegionHeight = 0.35f;
        [Tooltip("인식 영역을 화면에 표시할 가이드 박스(선택)")]
        [SerializeField] private RectTransform scanRegionGuide;

        [Header("스캔 설정")]
        [Tooltip("디코딩 시도 간격(초). 너무 짧으면 프레임이 끊길 수 있음.")]
        [SerializeField] private float scanInterval = 0.35f;
        [Tooltip("시도할 바코드 포맷. 넓게 열수록 오인식이 늘어난다 — 특히 UPC_E/EAN_8처럼 짧은 규격은 " +
                 "노이즈에서도 잘 '읽혀서', 매번 다른 코드가 튀어나오며 중복 억제를 무력화한다. 쓸 것만 켤 것.")]
        [SerializeField] private BarcodeFormats formats = BarcodeFormats.Ean13;

        [Header("연속 스캔 설정")]
        [Tooltip("같은 코드를 이 시간(초) 안에 다시 인식하면 중복 이벤트를 무시함. 쿨다운은 코드별로 따로 흐름")]
        [SerializeField] private float duplicateSuppressSeconds = 3f;
        [Tooltip("아무 바코드도 안 보이는 상태가 이 시간(초)만큼 이어지면 대상이 화면에서 벗어난 것으로 보고 " +
                 "모든 코드의 쿨다운을 해제. 프레임 수가 아니라 시간이라 scanInterval을 바꿔도 체감이 그대로다.")]
        [Min(0f)]
        [SerializeField] private float missSecondsToRearm = 1.5f;

        /// <summary>중복 억제를 통과한 인식 결과.</summary>
        public event Action<BarcodeScanResult> Detected;

        /// <summary>디코딩 루프가 도는 중인지. 앱 일시정지/컴포넌트 비활성 중에는 false가 된다.</summary>
        public bool IsScanning { get; private set; }

        private WebCamSource source;
        private WebCamTexture texture;
        private IBarcodeReaderGeneric barcodeReader;
        private Coroutine scanRoutine;

        // 코드별 마지막 발행 시각. 슬롯이 하나뿐이면 한 대상에 바코드가 둘 이상 붙어 있을 때
        // (EAN-13과 CODE-39가 같이 인쇄된 책) 번갈아 잡히며 서로의 쿨다운을 밀어내 버린다.
        private readonly Dictionary<string, float> lastFiredTimes = new Dictionary<string, float>();

        // 만료 항목을 걷어낼 때 재사용하는 버퍼. Dictionary는 순회 도중 제거가 안 된다.
        private readonly List<string> expiredCodes = new List<string>();

        // 항목 수가 이 값을 넘으면 새 코드를 넣기 전에 만료된 것들을 정리한다. 바코드가 계속 보여서
        // 미스 구간(전체 해제)이 한 번도 오지 않는 세션에서 사전이 무한히 자라는 걸 막는 유일한 경로다.
        private const int PruneThreshold = 32;

        // 연속 미스가 시작된 시각. 음수면 미스 구간이 아니라는 뜻.
        private float missStreakStartTime = -1f;

        // 가이드를 마지막으로 배치할 때 쓴 videoRotationAngle. 화면을 돌리면 이 값이 바뀌므로
        // 그때만 다시 계산한다. int.MinValue는 "아직 배치한 적 없음".
        private int lastGuideRotation = int.MinValue;

        // 매 스캔마다 새로 할당하면 1920x1080 기준 스캔당 수 MB가 GC로 흘러간다.
        // 해상도나 스캔 영역이 바뀔 때만 재할당하도록 버퍼를 들고 있는다.
        private Color32[] frameBuffer;
        private byte[] rgbaBuffer;

        private void Awake()
        {
            source = GetComponent<WebCamSource>();
            RebuildReader();

            // OnEnable이 초기화를 걸기 전에 끝나야 해서 Start가 아니라 Awake에서 배치한다.
            ApplyScanRegionGuide();
        }

        private void OnValidate()
        {
            // 인스펙터에서 포맷을 바꿔도 리더는 Awake에서 한 번 만든 그대로다. 플레이 중이면 다시 만든다.
            if (Application.isPlaying && barcodeReader != null)
            {
                RebuildReader();
            }
        }

        /// <summary>현재 <c>formats</c> 설정으로 디코더를 다시 만든다. 런타임에 포맷을 바꾼 뒤 호출한다.</summary>
        public void RebuildReader()
        {
            List<BarcodeFormat> possibleFormats = formats.ToZXingFormats();

            if (possibleFormats.Count == 0)
            {
                // ZXing은 빈 PossibleFormats를 "전부 시도"로 해석한다. 아무것도 안 고른 실수가
                // 가장 넓은 설정으로 둔갑하는 셈이라 명시적으로 막는다.
                Debug.LogWarning($"[{nameof(BarcodeScannerController)}] 인식할 포맷이 하나도 선택되지 않아 EAN-13으로 대체합니다.", this);
                possibleFormats.Add(BarcodeFormat.EAN_13);
            }

            // 설치된 ZXing.Net 0.16.11 (lib/netstandard2.1)에는 Unity 전용 BarcodeReader(Color32[] 오버로드)가 없다.
            // 대신 BarcodeReaderGeneric + byte[](RGBA32) Decode 오버로드를 사용한다.
            // AutoRotate는 실패할 때마다 비트맵을 90도 돌려 다시 시도한다. 회전본마다 휘도 배열과
            // BitMatrix가 새로 생겨 스캔당 할당이 몇 배로 뛴다(실기기 Profiler에서 스캔당 1.2MB /
            // 4806회, ScanLoop self 25ms). 그런데 크롭은 가로로 납작한 띠(기본 0.85 x 0.15)라
            // 세로로 선 바코드는 애초에 영역 안에 들어오지 못한다. 값을 치를 이유가 없어 끈다.
            //
            // TryHarder는 유지한다. 흐릿하거나 대비가 낮은 바코드의 인식률을 실제로 끌어올리고,
            // 08-15 실기기 검증(c8/c9)이 이 설정으로 통과했다.
            barcodeReader = new BarcodeReaderGeneric
            {
                AutoRotate = false,
                Options = new DecodingOptions
                {
                    TryHarder = true,
                    PossibleFormats = possibleFormats
                }
            };
        }

        private void OnEnable()
        {
            // RequireComponent는 에디터에서 컴포넌트를 "추가할 때"만 동봉해 준다. 예전 씬에서 올라온
            // 오브젝트에는 WebCamSource가 없을 수 있어 여기서 한 번 더 확인한다.
            if (source == null)
            {
                Debug.LogError($"[{nameof(BarcodeScannerController)}] 같은 오브젝트에 {nameof(WebCamSource)}가 없습니다.", this);
                return;
            }

            source.TextureChanged += OnTextureChanged;
            OnTextureChanged(source.Texture);
        }

        private void OnDisable()
        {
            if (source != null)
            {
                source.TextureChanged -= OnTextureChanged;
            }

            StopLoop();
        }

        /// <summary>스캔을 요청합니다. 카메라 준비 전이거나 앱이 일시정지 중이면 가능해지는 시점에 자동으로 시작됩니다.</summary>
        public void StartScanning()
        {
            if (source != null)
            {
                source.StartSource();
            }
        }

        /// <summary>카메라를 끄고 스캔을 중단합니다. 이후 앱 복귀나 컴포넌트 재활성으로 자동 재개되지 않습니다.</summary>
        public void StopScanning()
        {
            if (source != null)
            {
                source.StopSource();
            }
        }

        /// <summary>중복 억제 상태를 지웁니다. 직전과 같은 코드를 곧바로 다시 발행할 수 있게 됩니다.</summary>
        public void ResetSuppression()
        {
            ClearCooldowns();
            missStreakStartTime = -1f;
        }

        /// <summary>모든 코드의 쿨다운을 해제한다. 사전을 비우는 것이 곧 만료 항목 정리이기도 하다.</summary>
        private void ClearCooldowns()
        {
            if (lastFiredTimes.Count > 0)
            {
                lastFiredTimes.Clear();
            }
        }

        private void OnTextureChanged(WebCamTexture newTexture)
        {
            StopLoop();
            texture = newTexture;

            // 카메라를 다시 열었을 때 직전 코드의 쿨다운이 남아 첫 인식이 씹히지 않도록 초기화.
            ResetSuppression();

            // 카메라가 없으면 스캔 영역이라는 것도 없다. 프리뷰가 꺼진 자리에 가이드만 남으면
            // 권한 거부 화면에 뜻 없는 초록 박스가 떠 있게 된다.
            if (scanRegionGuide != null)
            {
                scanRegionGuide.gameObject.SetActive(texture != null);
            }

            // 새 텍스처의 회전으로 다시 배치되도록 강제한다.
            lastGuideRotation = int.MinValue;

            if (texture == null)
            {
                return;
            }

            IsScanning = true;
            scanRoutine = StartCoroutine(ScanLoop());
        }

        private void StopLoop()
        {
            IsScanning = false;

            if (scanRoutine != null)
            {
                StopCoroutine(scanRoutine);
                scanRoutine = null;
            }

            // 카메라를 닫은 동안 수 MB짜리 프레임 버퍼를 붙들고 있을 이유가 없다.
            // 다시 켜면 첫 프레임에서 한 번만 재할당된다.
            frameBuffer = null;
            rgbaBuffer = null;
        }

        /// <summary>scanRegionWidth/Height 비율대로 가이드 박스를 화면 중앙에 배치한다.</summary>
        /// <summary>
        /// 가이드를 실제 크롭 영역 위에 겹친다.
        ///
        /// 가이드는 프리뷰 RawImage의 자식이어야 한다. 크롭은 카메라 텍스처를 기준으로 잡히는데
        /// (<see cref="CropToRgbaBuffer"/>), 프리뷰 rect가 곧 텍스처 공간이고 회전도 거기 걸려 있어
        /// 자식으로 두면 둘이 저절로 맞는다. Canvas에 걸면 레터박스만큼 어긋난다 — 화면이 2640x1080이고
        /// 프리뷰가 1920x1080이면 가이드가 실제보다 37.5% 넓게 그려진다.
        /// </summary>
        private void ApplyScanRegionGuide()
        {
            if (scanRegionGuide == null)
            {
                return;
            }

            // 크롭과 같은 교환 규칙을 써야 한다. 어긋나면 가이드가 실제와 90도 틀어진다.
            int rotation = texture != null ? texture.videoRotationAngle : 0;
            bool isSideways = rotation == 90 || rotation == 270;
            lastGuideRotation = rotation;

            float halfWidth = (isSideways ? scanRegionHeight : scanRegionWidth) / 2f;
            float halfHeight = (isSideways ? scanRegionWidth : scanRegionHeight) / 2f;
            scanRegionGuide.anchorMin = new Vector2(0.5f - halfWidth, 0.5f - halfHeight);
            scanRegionGuide.anchorMax = new Vector2(0.5f + halfWidth, 0.5f + halfHeight);
            scanRegionGuide.offsetMin = Vector2.zero;
            scanRegionGuide.offsetMax = Vector2.zero;
        }

        private IEnumerator ScanLoop()
        {
            // 실제 프레임이 들어올 때까지 대기 (초기값은 16x16 더미 텍스처인 경우가 많음)
            while (texture != null && texture.width <= 16)
            {
                yield return null;
            }

            var wait = new WaitForSeconds(scanInterval);

            while (IsScanning && texture != null)
            {
                // 화면을 돌리면 크롭의 가로/세로가 교환되므로 가이드도 따라가야 한다.
                // 회전이 바뀔 때만 도는 경로라 정상 상태에서는 비교 한 번이 전부다.
                if (texture.videoRotationAngle != lastGuideRotation)
                {
                    ApplyScanRegionGuide();
                }

                if (texture.didUpdateThisFrame)
                {
                    TryDecodeCurrentFrame();
                }

                yield return wait;
            }
        }

        private void TryDecodeCurrentFrame()
        {
            // width/height는 픽셀을 읽어오기 "전에" 읽어서 스냅샷을 맞춘다.
            // 순서가 바뀌면 그 사이 카메라가 해상도를 바꿀 때 배열 길이와 어긋나 크롭에서 범위 밖 접근이 날 수 있다.
            int rawWidth = texture.width;
            int rawHeight = texture.height;
            int pixelCount = rawWidth * rawHeight;

            if (pixelCount <= 0)
            {
                return;
            }

            if (frameBuffer == null || frameBuffer.Length != pixelCount)
            {
                frameBuffer = new Color32[pixelCount];
            }

            // 버퍼를 잡는 사이 해상도가 바뀌었다면 이번 프레임은 건너뛴다(GetPixels32가 길이 불일치로 던진다).
            if (texture.width != rawWidth || texture.height != rawHeight)
            {
                return;
            }

            texture.GetPixels32(frameBuffer);

            CropToRgbaBuffer(rawWidth, rawHeight, out int cropWidth, out int cropHeight);

            Result result = barcodeReader.Decode(rgbaBuffer, cropWidth, cropHeight, RGBLuminanceSource.BitmapFormat.RGBA32);

            if (result == null)
            {
                // 아무 바코드도 안 읽히는 상태가 충분히 이어지면 "화면에서 벗어났다"고 보고 쿨다운을 해제한다.
                // 단발성 블러 한두 프레임으로 바로 풀리면 쿨다운이 무의미해지므로 시간으로 완충한다.
                // 프레임 수를 세지 않는 이유: 그러면 scanInterval을 만질 때마다 실제 대기 시간이 같이 흔들린다.
                if (missStreakStartTime < 0f)
                {
                    missStreakStartTime = Time.time;
                }

                if (Time.time - missStreakStartTime >= missSecondsToRearm)
                {
                    ClearCooldowns();
                }
                return;
            }

            missStreakStartTime = -1f;
            HandleDecoded(result.Text, result.BarcodeFormat);
        }

        /// <summary>
        /// 같은 코드의 중복 발행을 쿨다운 동안 억제하고, 새 코드면 바로 통과시킨다.
        /// 쿨다운은 코드마다 따로 흐르므로, 사이에 다른 코드가 끼어들어도 이 코드의 억제는 유지된다.
        /// </summary>
        private void HandleDecoded(string code, BarcodeFormat format)
        {
            float now = Time.time;

            bool known = lastFiredTimes.TryGetValue(code, out float firedAt);
            if (known && now - firedAt < duplicateSuppressSeconds)
            {
                return;
            }

            // 이미 있는 코드는 사전을 키우지 않으니, 새 코드를 넣기 직전에만 정리하면 된다.
            if (!known && lastFiredTimes.Count >= PruneThreshold)
            {
                PruneExpired(now);
            }

            lastFiredTimes[code] = now;

            Detected?.Invoke(new BarcodeScanResult(code, format, now));
        }

        /// <summary>쿨다운이 이미 지나 더는 아무것도 억제하지 못하는 항목을 사전에서 지운다.</summary>
        private void PruneExpired(float now)
        {
            expiredCodes.Clear();

            foreach (KeyValuePair<string, float> entry in lastFiredTimes)
            {
                if (now - entry.Value >= duplicateSuppressSeconds)
                {
                    expiredCodes.Add(entry.Key);
                }
            }

            foreach (string expired in expiredCodes)
            {
                lastFiredTimes.Remove(expired);
            }
        }

        /// <summary>
        /// scanRegionWidth/Height 비율만큼 원본 프레임 중앙을 잘라 rgbaBuffer에 RGBA32로 채운다.
        /// scanRegion 비율은 화면(회전 후) 기준이라, 세로로 회전 중이면 raw width/height에 대응하는 비율을 서로 바꿔 적용한다.
        /// 중앙 기준으로 대칭 크롭이라 회전 방향(시계/반시계) 부호를 몰라도 결과가 항상 맞다.
        ///
        /// Color32는 r,g,b,a 4바이트 블리터블 구조체라 픽셀 배열을 그대로 RGBA32 바이트로 재해석할 수 있다.
        /// 덕분에 크롭용 Color32[] 중간 버퍼 없이 원본에서 rgbaBuffer로 행 단위 복사 한 번에 끝난다.
        /// </summary>
        private void CropToRgbaBuffer(int rawWidth, int rawHeight, out int cropWidth, out int cropHeight)
        {
            bool isSideways = texture.videoRotationAngle == 90 || texture.videoRotationAngle == 270;
            float rawWidthFraction = isSideways ? scanRegionHeight : scanRegionWidth;
            float rawHeightFraction = isSideways ? scanRegionWidth : scanRegionHeight;

            cropWidth = Mathf.Clamp(Mathf.RoundToInt(rawWidth * rawWidthFraction), 1, rawWidth);
            cropHeight = Mathf.Clamp(Mathf.RoundToInt(rawHeight * rawHeightFraction), 1, rawHeight);
            int offsetX = (rawWidth - cropWidth) / 2;
            int offsetY = (rawHeight - cropHeight) / 2;

            int rowBytes = cropWidth * 4;
            int totalBytes = rowBytes * cropHeight;

            // ZXing의 RGBLuminanceSource는 width*height*4 바이트를 기대한다. 남는 뒷부분을 무시해 준다는 보장이 없어
            // 길이를 정확히 맞춘다. 해상도나 스캔 영역이 바뀔 때만 재할당되므로 정상 상태에선 할당이 없다.
            if (rgbaBuffer == null || rgbaBuffer.Length != totalBytes)
            {
                rgbaBuffer = new byte[totalBytes];
            }

            GCHandle handle = GCHandle.Alloc(frameBuffer, GCHandleType.Pinned);
            try
            {
                IntPtr basePtr = handle.AddrOfPinnedObject();
                for (int row = 0; row < cropHeight; row++)
                {
                    IntPtr sourceRow = IntPtr.Add(basePtr, ((offsetY + row) * rawWidth + offsetX) * 4);
                    Marshal.Copy(sourceRow, rgbaBuffer, row * rowBytes, rowBytes);
                }
            }
            finally
            {
                handle.Free();
            }
        }
    }
}
