# Barcode Scanner

`WebCamTexture`로 후면 카메라 프레임을 받아 ZXing.Net으로 1D 바코드를 디코딩하는 Unity 패키지입니다.
ZXing.Net 0.16.11(`Runtime/Plugins/zxing.dll`)을 동봉하고 있어 별도 설치가 필요 없습니다.

> **주의:** 이 패키지를 쓰는 프로젝트에 NuGetForUnity 등으로 ZXing.Net을 따로 설치하면
> 어셈블리가 두 벌이 되어 "Multiple precompiled assemblies with the same name" 에러가 납니다. 둘 중 하나만 두세요.

## 설치

패키지가 리포 루트가 아니라 `Packages/` 아래에 있으므로 `?path=`가 필요합니다.
**Window > Package Manager > + > Install package from git URL**에 아래를 넣으세요.

```
https://github.com/Seok-Min-Lee/barcode-scanner.git?path=/Packages/com.bameoki.barcodescanner
```

## 구성

| 컴포넌트 | 역할 | 필수 |
|---|---|---|
| `WebCamSource` | 카메라 권한, 디바이스 선택, `WebCamTexture` 수명주기 | O |
| `BarcodeScannerController` | 크롭, 디코딩 루프, 중복 억제, `Detected` 이벤트 | O |
| `WebCamPreview` | RawImage에 프리뷰 표시(회전·미러 보정, 크기 계산) | 선택 |
| `BarcodeFilter` | 포맷·접두·접미·길이·숫자 규칙으로 걸러 재발행 | 선택 |
| `BarcodeScannerStatusText` | 상태/결과를 TMP 텍스트와 콘솔로 출력 | 선택 |

`WebCamSource` + `BarcodeScannerController`를 같은 GameObject에 붙이면 동작합니다.
프리뷰 없이 텍스처만 쓰거나 uGUI를 안 쓰는 경우에도 스캔은 그대로 됩니다.

## 사용

```csharp
using Bameoki.BarcodeScanner;

public sealed class Example : MonoBehaviour
{
    [SerializeField] private BarcodeScannerController scanner;

    private void OnEnable()  => scanner.Detected += OnDetected;
    private void OnDisable() => scanner.Detected -= OnDetected;

    private void OnDetected(BarcodeScanResult result)
    {
        Debug.Log($"{result.Format}: {result.Text}");
    }
}
```

`StartScanning()` / `StopScanning()`으로 제어합니다. 카메라 준비 전에 `StartScanning()`을 호출해도
무시되지 않고 준비되는 시점에 자동으로 이어집니다.

컴포넌트가 활성화되면 권한 확인 후 **자동으로 스캔이 시작됩니다.** `WebCamSource`의
`Start On Enable`(기본 `true`)을 끄면 `StartSource()`를 부를 때까지 기다립니다.

이 토글을 끄면 **권한 요청도 함께 미뤄집니다.** 스캔을 시작하지도 않았는데 카메라 권한
다이얼로그가 뜨는 건 놀라운 동작이기 때문입니다. 시작 버튼을 두는 앱이라면 끄고, 버튼의
`onClick`에 `StartSource()`를 연결하세요.

## 인식 포맷

`BarcodeScannerController`의 `Formats`에서 시도할 포맷을 고릅니다. 기본값은 `Ean13` 하나입니다.

**넓게 열지 마세요.** UPC_E나 EAN_8처럼 짧은 규격은 노이즈에서도 곧잘 "읽혀서", 같은 대상을
비추는 동안 매번 다른 코드가 튀어나옵니다. 실기기에서 8개 1D 포맷을 모두 켜고 측정했을 때
정상 인식 3건 대비 UPC_E 오인식이 8건이었습니다. 오인식 하나하나가 `Detected` 이벤트로
나가는 데다, 미스 구간이 계속 끊겨 쿨다운 해제 판정도 흐려집니다.

포맷을 늘릴수록 프레임당 디코딩 비용도 함께 늡니다. 런타임에 값을 바꿨다면
`RebuildReader()`를 호출하세요(인스펙터에서 플레이 중 수정하면 자동으로 다시 만듭니다).

2D 포맷(QR 등)은 고를 수 있지만, 기본 스캔 영역이 바코드용으로 가로 납작하게 잡혀 있으니
`Scan Region Height`도 같이 넓혀야 합니다.

`AutoRotate`는 꺼 두었습니다. 실패할 때마다 비트맵을 90도 돌려 다시 시도하느라 스캔당 할당이
몇 배로 뛰는데(실기기 측정 1.2MB/스캔), 스캔 영역이 가로로 납작해서 세로로 선 바코드는 애초에
들어오지도 못하기 때문입니다.

## 스캔 영역 가이드

`Scan Region Guide`에 연결한 RectTransform은 **프리뷰 RawImage의 자식이어야 합니다.**

크롭은 카메라 텍스처를 기준으로 잡히고, 프리뷰 RawImage의 rect가 곧 그 텍스처 공간입니다.
회전도 거기 걸려 있어서, 자식으로 두면 가이드가 실제 스캔 영역과 저절로 맞고 화면을 돌려도
따라갑니다.

**Canvas 바로 아래에 두면 어긋납니다.** 프리뷰는 비율을 지키느라 레터박스가 생기는데 Canvas는
화면 전체라, 그 차이만큼 가이드가 실제보다 넓게 그려집니다. 화면 2640×1080에 프리뷰가
1920×1080이면 37.5% 넓어집니다 — 실제로는 스캔하지 않는 영역을 스캔한다고 표시하는 셈입니다.

카메라가 열려 있지 않은 동안에는 가이드가 자동으로 숨겨집니다.

## 결과 거르기

`BarcodeFilter`는 다음 조건을 모두 만족한 결과만 `On Matched`로 발행합니다. 비워둔 항목은
검사하지 않습니다.

| 항목 | 기본값 | 의미 |
|---|---|---|
| `Formats` | `Ean13` | 이 포맷만 통과 |
| `Prefixes` | `978`, `979` | 이 중 하나로 시작해야 통과 |
| `Suffixes` | (없음) | 이 중 하나로 끝나야 통과 |
| `Exact Length` | `13` | 정확히 이 길이. `0`이면 검사 안 함 |
| `Digits Only` | `true` | 숫자로만 이루어져야 통과 |

기본값이 곧 ISBN-13 설정입니다. 접두 검사는 장식이 아닙니다 — EAN-13 체크섬을 통과하는
오인식이 실제로 존재하기 때문에(`9791139729771` → `9197139729771`처럼 짝수 자리 두 개가
교환되면 체크섬은 그대로 맞습니다) 접두 검사가 마지막 방어선입니다.

규칙이 여러 개 필요하면 빈 자식 오브젝트에 `BarcodeFilter`를 하나씩 붙이고 `Controller`를
같은 값으로 지정하세요.

## 안드로이드

`Runtime/Plugins/Android/BarcodeScanner.androidlib/`가 `android.permission.CAMERA`를
라이브러리 매니페스트로 병합합니다. 쓰는 쪽 앱의 `Assets/Plugins/Android/AndroidManifest.xml`에
카메라 권한을 따로 넣을 필요가 없습니다.

이 폴더에는 액티비티나 `<application>` 속성을 **절대 넣지 마세요.** 쓰는 쪽 앱의 진입점을 덮어씁니다.

`build.gradle`을 직접 두고 있습니다. Unity가 `.androidlib`용으로 자동 생성하는 파일에는
`namespace`가 빠져 있어서 AGP 8에서 `Namespace not specified`로 빌드가 실패하기 때문입니다.
대신 `compileSdk`/`buildToolsVersion`이 그 파일에 고정돼 있으니, Android SDK를 올리면
`Runtime/Plugins/Android/BarcodeScanner.androidlib/build.gradle`도 같이 맞춰야 합니다.

## iOS

`Info.plist`의 `NSCameraUsageDescription`(Player Settings > Other Settings > Camera Usage Description)이
비어 있으면 카메라 접근 시 앱이 종료됩니다.

비어 있는 채로 iOS 빌드를 시작하면 이 패키지가 **빌드를 실패시킵니다**
(`Editor/CameraUsageDescriptionCheck.cs`). 실기기에서 앱이 조용히 죽는 것보다 빌드 시점에
막는 편이 싸기 때문입니다.

## 중복 억제

같은 코드를 연달아 발행하지 않도록 두 가지가 함께 걸립니다.

| 항목 | 기본값 | 의미 |
|---|---|---|
| `Duplicate Suppress Seconds` | `3` | 같은 코드를 이 시간 안에 다시 읽으면 무시 |
| `Miss Seconds To Rearm` | `1.5` | 아무 바코드도 안 보이는 상태가 이만큼 이어지면 모든 쿨다운 해제 |

쿨다운은 **코드별로 따로** 흐릅니다. 한 대상에 바코드가 두 개(예: EAN-13 + CODE-39) 붙어 있어
번갈아 인식되더라도 서로의 쿨다운을 밀어내지 않습니다.

해제 조건은 프레임 수가 아니라 경과 시간입니다. `Scan Interval`을 바꿔도 실제 대기 시간이
따라 흔들리지 않습니다. 대상을 치웠다가 다시 대면 `Miss Seconds To Rearm` 뒤에 즉시
다시 읽힙니다.

`ResetSuppression()`으로 언제든 직접 지울 수 있고, 카메라를 다시 열 때도 자동으로 지워집니다.

> `Time.time`은 앱이 백그라운드인 동안 멈춥니다. 홈으로 나갔다 돌아오는 시간은 쿨다운에
> 쌓이지 않지만, 카메라 재개 시 어차피 억제 상태가 초기화되므로 첫 인식은 그대로 발행됩니다.
