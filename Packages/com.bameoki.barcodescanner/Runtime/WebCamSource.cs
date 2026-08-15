using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Bameoki.BarcodeScanner
{
    /// <summary>
    /// 카메라 권한, 디바이스 선택, <see cref="WebCamTexture"/>의 수명주기만 담당한다.
    /// 디코딩과 미리보기는 <see cref="TextureChanged"/>를 구독하는 쪽에서 처리한다.
    ///
    /// "사용자가 원하는 상태"(<see cref="wantsCamera"/>)와 "카메라의 실제 상태"(<see cref="IsRunning"/>)를
    /// 나눠서 들고 있기 때문에, 앱 일시정지나 컴포넌트 비활성으로 카메라를 잠시 닫아도 복귀 시
    /// 자동 재개 여부를 정확히 구분할 수 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WebCamSource : MonoBehaviour
    {
        [Header("카메라 설정")]
        [Tooltip("요청 해상도 상한. 지정하지 않으면 기기가 센서 원본(수천만 화소)을 그대로 줄 수 있는데, " +
                 "그 크기만큼 픽셀 배열을 잡다 메모리가 폭발해 OS가 앱을 강제 종료(OOM kill)시키는 걸 실기기에서 확인했다.")]
        [SerializeField] private int requestedWidth = 1920;
        [SerializeField] private int requestedHeight = 1080;
        [SerializeField] private int requestedFps = 30;
        [Tooltip("권한 허용 직후 카메라 목록이 채워질 때까지 기다리는 최대 시간(초)")]
        [SerializeField] private float deviceDiscoveryTimeout = 3f;

        [Tooltip("컴포넌트가 활성화되면 바로 스캔을 시작할지. 끄면 StartSource()를 부를 때까지 " +
                 "카메라는 물론 권한 요청도 하지 않는다 — 스캔을 시작하지도 않았는데 권한 " +
                 "다이얼로그가 뜨는 걸 막기 위해서다. 시작 버튼을 두는 앱이라면 꺼야 한다.")]
        [SerializeField] private bool startOnEnable = true;

        /// <summary>
        /// 새 카메라가 열리면 그 텍스처를, 닫히면 null을 전달한다.
        /// 일시정지 복귀 때마다 <see cref="WebCamTexture"/>를 새로 만들기 때문에 프로퍼티만으로는 부족하다.
        /// null 통지는 텍스처를 Destroy 하기 <em>전에</em> 보내므로, 구독자는 그 시점에 참조를 놓으면 된다.
        /// </summary>
        public event Action<WebCamTexture> TextureChanged;

        /// <summary>권한 거부, 디바이스 없음 등 사용자에게 알릴 만한 상태 변화.</summary>
        public event Action<ScannerStatus> StatusChanged;

        /// <summary>현재 열려 있는 카메라 텍스처. 닫혀 있으면 null.</summary>
        public WebCamTexture Texture { get; private set; }

        /// <summary>카메라가 실제로 도는 중인지. 앱 일시정지/컴포넌트 비활성 중에는 false가 된다.</summary>
        public bool IsRunning { get; private set; }

        // 권한/디바이스 확인이 끝나 카메라를 열 수 있는 상태인지.
        private bool cameraReady;

        // 초기화 코루틴이 진행 중인지. Coroutine 핸들 대신 플래그를 쓰는 이유는, 에디터처럼 디바이스가 즉시
        // 잡히는 환경에서는 Initialize()가 첫 yield 없이 동기 완료돼 StartCoroutine() 반환값이
        // 코루틴 안에서 비운 핸들을 다시 덮어써 버리기 때문이다.
        private bool initializing;

        // 사용자가 원하는 상태. 앱이 백그라운드로 가거나 컴포넌트가 꺼져서 잠시 카메라를 닫아도 이 값은 유지되고,
        // 복귀 시 이 값이 true일 때만 자동으로 다시 켠다.
        private bool wantsCamera;
        private bool applicationPaused;

        private void OnEnable()
        {
            // 아직 권한/디바이스 확인 전이면 초기화부터. (첫 실행뿐 아니라, 권한 거부로 초기화가 중단된 뒤
            // 컴포넌트를 다시 켰을 때 재시도하는 경로이기도 하다.)
            if (!cameraReady)
            {
                // startOnEnable이 꺼져 있으면 StartSource()가 불릴 때까지 초기화 자체를 미룬다.
                // wantsCamera가 이미 true인 건 준비 전에 StartSource()가 불렸다는 뜻이라 이어서 진행한다.
                if (startOnEnable || wantsCamera)
                {
                    BeginInitialize();
                }
                return;
            }

            if (wantsCamera && !applicationPaused)
            {
                Open();
            }
        }

        private void OnDisable()
        {
            // 컴포넌트를 꺼도 카메라가 계속 돌면 배터리를 먹고 기기의 카메라 사용 표시등도 켜진 채로 남는다.
            // wantsCamera는 건드리지 않아서 다시 켜면 이어서 동작한다.
            Close();

            // 비활성화되면 실행 중이던 코루틴이 Unity에 의해 중단되므로 플래그도 같이 내린다.
            // (그대로 두면 OnEnable에서 "이미 초기화 중"으로 오판해 영영 초기화되지 않는다.)
            if (!cameraReady)
            {
                initializing = false;
            }
        }

        private void OnDestroy()
        {
            Close();
        }

        /// <summary>
        /// 앱이 백그라운드로 가면 안드로이드가 카메라 핸들을 회수해서, 복귀해도 프리뷰가 멈춘 채로 남는다.
        /// 일시정지 때 완전히 닫고 복귀 때 새로 여는 게 가장 확실하다.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;

            if (paused)
            {
                Close();
                return;
            }

            if (cameraReady && wantsCamera && isActiveAndEnabled)
            {
                Open();
            }
        }

        /// <summary>카메라를 요청합니다. 준비 전이거나 앱이 일시정지 중이면 가능해지는 시점에 자동으로 열립니다.</summary>
        public void StartSource()
        {
            wantsCamera = true;

            if (!cameraReady)
            {
                // startOnEnable을 꺼둔 구성에서는 이 호출이 초기화의 방아쇠가 된다.
                // 비활성 상태에서는 코루틴을 못 돌리므로 다음 OnEnable이 이어받는다(wantsCamera가 남아 있다).
                if (isActiveAndEnabled)
                {
                    BeginInitialize();
                }
                return;
            }

            if (applicationPaused || !isActiveAndEnabled)
            {
                return;
            }

            Open();
        }

        /// <summary>카메라를 닫습니다. 이후 앱 복귀나 컴포넌트 재활성으로 자동 재개되지 않습니다.</summary>
        public void StopSource()
        {
            wantsCamera = false;
            Close();
        }

        private void BeginInitialize()
        {
            if (initializing)
            {
                return;
            }

            initializing = true;
            StartCoroutine(Initialize());
        }

        private IEnumerator Initialize()
        {
            StatusChanged?.Invoke(ScannerStatus.Initializing);

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                yield return RequestCameraPermission();

                if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                {
                    initializing = false;
                    StatusChanged?.Invoke(ScannerStatus.PermissionDenied);
                    yield break;
                }
            }
#endif
            // 안드로이드에서는 권한이 막 허용된 직후 몇 프레임 동안 WebCamTexture.devices가 비어 있을 수 있다.
            // 여기서 곧장 실패 처리하면 권한을 허용한 첫 실행에서 항상 "카메라를 찾을 수 없습니다"가 뜬다.
            float deadline = Time.realtimeSinceStartup + deviceDiscoveryTimeout;
            while (WebCamTexture.devices.Length == 0 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            if (WebCamTexture.devices.Length == 0)
            {
                initializing = false;
                StatusChanged?.Invoke(ScannerStatus.NoCameraFound);
                yield break;
            }

            cameraReady = true;
            initializing = false;

            // startOnEnable이 꺼져 있어도, 초기화 전에 StartSource()가 불렸다면 그 호출은
            // "준비되면 열어달라"는 예약이므로 여기서 이어서 연다.
            if (startOnEnable || wantsCamera)
            {
                StartSource();
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private IEnumerator RequestCameraPermission()
        {
            bool resolved = false;

            // HasUserAuthorizedPermission만 폴링하면 사용자가 "거부" 또는 "다시 묻지 않음"을 선택했을 때
            // 영원히 false라서 코루틴이 무한 대기에 빠진다. 거부도 콜백으로 받아 빠져나온다.
            // (PermissionDeniedAndDontAskAgain은 Unity 6에서 deprecated이고 PermissionDenied로 들어온다.)
            PermissionCallbacks callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => resolved = true;
            callbacks.PermissionDenied += _ => resolved = true;
            Permission.RequestUserPermission(Permission.Camera, callbacks);

            // 권한 다이얼로그 때문에 앱이 일시정지됐다 돌아오는 과정에서 콜백을 놓치는 사례가 있어,
            // 허용된 경우는 폴링으로도 한 번 더 확인한다.
            while (!resolved && !Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                yield return null;
            }
        }
#endif

        private void Open()
        {
            if (IsRunning)
            {
                return;
            }

            Texture = new WebCamTexture(PickBackFacingDevice(), requestedWidth, requestedHeight, requestedFps);
            Texture.Play();
            IsRunning = true;

            TextureChanged?.Invoke(Texture);
            StatusChanged?.Invoke(ScannerStatus.Scanning);
        }

        private void Close()
        {
            IsRunning = false;

            // 구독자가 참조를 놓을 기회를 준 뒤에 Destroy 한다. 순서가 바뀌면 RawImage가
            // 파괴된 텍스처를 한 프레임 붙들고 있게 된다.
            WebCamTexture closing = Texture;
            Texture = null;
            TextureChanged?.Invoke(null);

            if (closing != null)
            {
                closing.Stop();
                Destroy(closing);
            }

            StatusChanged?.Invoke(ScannerStatus.Idle);
        }

        private static string PickBackFacingDevice()
        {
            foreach (WebCamDevice device in WebCamTexture.devices)
            {
                if (!device.isFrontFacing)
                {
                    return device.name;
                }
            }
            return WebCamTexture.devices[0].name;
        }
    }
}
