using UnityEngine;
using UnityEngine.UI;

namespace Bameoki.BarcodeScanner
{
    /// <summary>
    /// <see cref="WebCamSource"/>의 텍스처를 RawImage에 띄우고 회전/미러를 맞춘다.
    /// 선택 컴포넌트다 — uGUI 없이 쓰거나 텍스처만 필요하면 붙이지 않아도 스캔은 그대로 동작한다.
    ///
    /// RawImage의 RectTransform 크기는 이 컴포넌트가 직접 계산한다. AspectRatioFitter는 쓰지 않는다.
    /// 회전이 같은 Transform에 걸려 있는데 그 컴포넌트는 회전을 모른 채 로컬 공간에서만 크기를 잡기 때문에,
    /// 90/270도에서 반드시 어긋난다. RawImage에 붙어 있으면 자동으로 비활성화한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WebCamPreview : MonoBehaviour
    {
        [SerializeField] private WebCamSource source;
        [SerializeField] private RawImage cameraPreview;

        private WebCamTexture texture;

        private int lastSyncedWidth;
        private int lastSyncedHeight;
        private int lastSyncedRotation;
        private Vector2 lastParentSize;

        private void Reset()
        {
            source = GetComponent<WebCamSource>();
        }

        private void Awake()
        {
            if (source == null)
            {
                source = GetComponent<WebCamSource>();
            }

            DisableAspectRatioFitter();
        }

        private void OnEnable()
        {
            if (source == null)
            {
                Debug.LogError($"[{nameof(WebCamPreview)}] {nameof(WebCamSource)}가 연결되지 않았습니다.", this);
                return;
            }

            source.TextureChanged += OnTextureChanged;

            // 소스가 먼저 열렸을 수도 있으므로 현재 상태를 한 번 따라잡는다.
            OnTextureChanged(source.Texture);
        }

        private void OnDisable()
        {
            if (source != null)
            {
                source.TextureChanged -= OnTextureChanged;
            }

            texture = null;
        }

        private void Update()
        {
            if (texture == null || cameraPreview == null)
            {
                return;
            }

            int width = texture.width;
            int height = texture.height;
            int rotation = texture.videoRotationAngle;

            // 초기 몇 프레임은 16x16 더미 텍스처라 이 값으로 비율을 맞추면 잠깐 정사각형이 보인다.
            if (width <= 16)
            {
                return;
            }

            // 해상도/회전이 그대로여도 화면 회전이나 해상도 변경으로 부모 크기가 달라지면 다시 맞춰야 한다.
            Vector2 parentSize = GetParentSize();

            if (width == lastSyncedWidth
                && height == lastSyncedHeight
                && rotation == lastSyncedRotation
                && parentSize == lastParentSize)
            {
                return;
            }

            lastSyncedWidth = width;
            lastSyncedHeight = height;
            lastSyncedRotation = rotation;
            lastParentSize = parentSize;

            ApplyPreviewTransform(width, height, rotation, parentSize);
        }

        private void OnTextureChanged(WebCamTexture newTexture)
        {
            texture = newTexture;

            if (cameraPreview == null)
            {
                return;
            }

            cameraPreview.texture = newTexture;

            // RawImage는 텍스처가 없으면 color 그대로 단색 사각형을 그린다(기본값이 흰색).
            // 권한 거부처럼 카메라가 끝내 열리지 않는 경로에서는 그 흰 판이 화면을 덮어,
            // 위에 얹은 안내 문구가 흰 글자면 통째로 사라진다. 그릴 게 없으면 아예 끈다.
            cameraPreview.enabled = newTexture != null;

            if (newTexture == null)
            {
                return;
            }

            // 실제 카메라 프레임이 들어와 정확한 해상도/회전값을 알기 전까지는(초기 몇 프레임 지연됨)
            // 회전 없이 부모를 가득 채워서, 이전 세션의 낡은 비율이나 기본 정방형 박스가 잠깐 보이는 걸 막는다.
            cameraPreview.rectTransform.localEulerAngles = Vector3.zero;
            cameraPreview.rectTransform.localScale = Vector3.one;
            SetRectSize(GetParentSize());

            lastSyncedWidth = 0;
            lastSyncedHeight = 0;
            lastSyncedRotation = int.MinValue;
            lastParentSize = Vector2.zero;
        }

        private void ApplyPreviewTransform(int width, int height, int rotationAngle, Vector2 parentSize)
        {
            cameraPreview.rectTransform.localEulerAngles = new Vector3(0f, 0f, -rotationAngle);

            // 세로 미러링을 localScale(Y축 반전)로 처리하면 같은 Transform의 회전과 합성되어
            // 90/270도에서는 단순 반전이 아니라 대각선 방향 반사가 되어 회전 방향이 반대로 보인다.
            // 회전과 분리되도록 UV 쪽에서 뒤집는다.
            cameraPreview.uvRect = texture.videoVerticallyMirrored
                ? new Rect(0f, 1f, 1f, -1f)
                : new Rect(0f, 0f, 1f, 1f);

            if (parentSize.x <= 0f || parentSize.y <= 0f)
            {
                return;
            }

            // 회전은 rect 전체에 걸리므로, "회전 후 화면에서 차지할 박스"를 기준으로 크기를 정해야 한다.
            // 90/270도에서는 부모의 가로/세로를 바꿔 놓고 그 안에 맞춘 뒤, 결과를 회전 전 크기로 그대로 쓴다.
            bool isSideways = rotationAngle == 90 || rotationAngle == 270;
            Vector2 box = isSideways ? new Vector2(parentSize.y, parentSize.x) : parentSize;

            // 텍스처는 rect에 늘려 그려지므로, 왜곡이 없으려면 회전 전 rect 비율이 텍스처 비율과 같아야 한다.
            // 카메라 프레임은 회전과 무관하게 항상 가로(width x height)로 들어오므로 여기서 뒤집으면 안 된다.
            float textureAspect = (float)width / height;

            float fitWidth = box.x;
            float fitHeight = fitWidth / textureAspect;
            if (fitHeight > box.y)
            {
                fitHeight = box.y;
                fitWidth = fitHeight * textureAspect;
            }

            SetRectSize(new Vector2(fitWidth, fitHeight));
        }

        private void SetRectSize(Vector2 size)
        {
            RectTransform rect = cameraPreview.rectTransform;

            // 앵커가 스트레치로 남아 있으면 sizeDelta가 "부모 대비 증분"으로 해석돼 크기가 틀어진다.
            // 중앙 고정으로 바꿔서 sizeDelta를 실제 크기로 쓴다.
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private Vector2 GetParentSize()
        {
            if (cameraPreview == null)
            {
                return Vector2.zero;
            }

            return cameraPreview.rectTransform.parent is RectTransform parent
                ? parent.rect.size
                : Vector2.zero;
        }

        /// <summary>
        /// AspectRatioFitter가 켜져 있으면 매 프레임 anchors/sizeDelta를 자기 값으로 덮어써서
        /// 여기서 계산한 크기가 무시된다. 회전을 고려하지 못하는 컴포넌트라 애초에 이 용도엔 맞지 않는다.
        /// </summary>
        private void DisableAspectRatioFitter()
        {
            if (cameraPreview == null)
            {
                return;
            }

            AspectRatioFitter fitter = cameraPreview.GetComponent<AspectRatioFitter>();
            if (fitter != null && fitter.enabled)
            {
                fitter.enabled = false;
                Debug.Log($"[{nameof(WebCamPreview)}] RawImage의 AspectRatioFitter를 껐습니다. " +
                          "회전이 걸린 프리뷰의 크기는 이 컴포넌트가 직접 계산합니다.", this);
            }
        }
    }
}
