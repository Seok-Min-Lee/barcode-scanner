using ZXing;

namespace Bameoki.BarcodeScanner
{
    /// <summary>디코딩에 성공한 바코드 한 건.</summary>
    public readonly struct BarcodeScanResult
    {
        /// <summary>디코딩된 원문. 포맷에 따라 숫자가 아닐 수도 있다.</summary>
        public readonly string Text;

        /// <summary>실제로 읽힌 심볼로지. 책 뒤표지처럼 여러 바코드가 인쇄된 경우 EAN-13이 아닐 수 있다.</summary>
        public readonly BarcodeFormat Format;

        /// <summary>인식 시각(<see cref="UnityEngine.Time.time"/> 기준).</summary>
        public readonly float Timestamp;

        public BarcodeScanResult(string text, BarcodeFormat format, float timestamp)
        {
            Text = text;
            Format = format;
            Timestamp = timestamp;
        }
    }

    /// <summary>카메라 소스의 상태. 화면에 띄울 문구는 이 값을 받는 쪽에서 만든다.</summary>
    public enum ScannerStatus
    {
        /// <summary>카메라가 닫혀 있음.</summary>
        Idle,

        /// <summary>권한 확인과 디바이스 검색 진행 중.</summary>
        Initializing,

        /// <summary>사용자가 카메라 권한을 거부함. "다시 묻지 않음"도 여기로 들어온다.</summary>
        PermissionDenied,

        /// <summary>권한은 있으나 사용 가능한 카메라가 없음.</summary>
        NoCameraFound,

        /// <summary>카메라가 열려 프레임이 들어오는 중.</summary>
        Scanning
    }
}
