using TMPro;
using UnityEngine;

namespace Bameoki.BarcodeScanner
{
    /// <summary>
    /// 스캐너 상태와 인식 결과를 TMP 텍스트와 콘솔로 내보낸다.
    /// 사람이 읽는 문구는 전부 여기에만 있고, 코어는 <see cref="ScannerStatus"/>와
    /// <see cref="BarcodeScanResult"/>만 던진다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BarcodeScannerStatusText : MonoBehaviour
    {
        [SerializeField] private WebCamSource source;
        [SerializeField] private BarcodeScannerController controller;
        [Tooltip("연결하면 이 필터를 통과한 결과를 필터 이름으로 구분해 표시한다(선택)")]
        [SerializeField] private BarcodeFilter filter;
        [SerializeField] private TextMeshProUGUI resultText;
        [Tooltip("같은 문구를 콘솔에도 남길지")]
        [SerializeField] private bool logToConsole = true;

        private void Reset()
        {
            source = GetComponent<WebCamSource>();
            controller = GetComponent<BarcodeScannerController>();
            filter = GetComponent<BarcodeFilter>();
        }

        private void Awake()
        {
            if (source == null)
            {
                source = GetComponent<WebCamSource>();
            }

            if (controller == null)
            {
                controller = GetComponent<BarcodeScannerController>();
            }

            if (filter == null)
            {
                filter = GetComponent<BarcodeFilter>();
            }
        }

        private void OnEnable()
        {
            if (source != null)
            {
                source.StatusChanged += OnStatusChanged;
            }

            if (controller != null)
            {
                controller.Detected += OnDetected;
            }
        }

        private void OnDisable()
        {
            if (source != null)
            {
                source.StatusChanged -= OnStatusChanged;
            }

            if (controller != null)
            {
                controller.Detected -= OnDetected;
            }
        }

        private void OnStatusChanged(ScannerStatus status)
        {
            switch (status)
            {
                case ScannerStatus.Initializing:
                    Show("카메라 준비 중...");
                    break;
                case ScannerStatus.PermissionDenied:
                    Show("카메라 권한이 거부되었습니다. 설정 > 앱 > 권한에서 카메라를 허용한 뒤 다시 시도하세요.");
                    break;
                case ScannerStatus.NoCameraFound:
                    Show("카메라를 찾을 수 없습니다.");
                    break;
            }
        }

        private void OnDetected(BarcodeScanResult result)
        {
            Show(filter != null && filter.Accepts(result)
                ? $"{filter.Label} 인식: {result.Text}"
                : $"바코드 인식({result.Format}): {result.Text}");
        }

        private void Show(string message)
        {
            if (logToConsole)
            {
                Debug.Log($"[BarcodeScanner] {message}");
            }

            if (resultText != null)
            {
                resultText.text = message;
            }
        }
    }
}
