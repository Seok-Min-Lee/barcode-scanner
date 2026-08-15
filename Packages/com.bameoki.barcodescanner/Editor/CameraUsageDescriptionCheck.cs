using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Bameoki.BarcodeScanner.Editor
{
    /// <summary>
    /// iOS 빌드 직전에 <c>NSCameraUsageDescription</c>이 채워져 있는지 확인한다.
    ///
    /// 비어 있으면 iOS는 카메라 접근 시점에 앱을 그냥 종료시킨다. 크래시 로그도 사용자에게는
    /// 원인이 드러나지 않아서, 빌드가 끝난 뒤 실기기에서야 발견하면 추적에 시간이 많이 든다.
    /// 빌드를 아예 실패시켜 그 자리에서 알리는 편이 싸다.
    /// </summary>
    public sealed class CameraUsageDescriptionCheck : IPreprocessBuildWithReport
    {
        // 다른 전처리기보다 먼저 돌 이유가 없다. 기본값을 쓴다.
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(PlayerSettings.iOS.cameraUsageDescription))
            {
                return;
            }

            throw new BuildFailedException(
                "com.bameoki.barcodescanner: Camera Usage Description이 비어 있습니다. " +
                "Player Settings > Other Settings > Camera Usage Description에 카메라를 쓰는 이유를 적으세요. " +
                "비어 있으면 iOS가 카메라 접근 시점에 앱을 종료시킵니다.");
        }
    }
}
