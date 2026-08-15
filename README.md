# barcode-scanner

Unity용 1D 바코드 스캐너 패키지(`com.bameoki.barcodescanner`)와, 그 패키지를 실기기에서
검증하기 위한 Unity 프로젝트입니다.

`WebCamTexture`로 후면 카메라 프레임을 받아 ZXing.Net으로 바코드를 디코딩합니다.
ZXing.Net 0.16.11을 `zxing.dll`로 동봉하고 있어 별도 설치가 필요 없습니다.

| | |
|---|---|
| 패키지 | `Packages/com.bameoki.barcodescanner` 0.1.0 |
| 네임스페이스 | `Bameoki.BarcodeScanner` |
| 환경 | Unity 6000.3.13f1 / URP 17.3.0 |

## 설치

패키지가 리포 루트가 아니라 `Packages/` 아래에 있으므로 `?path=`가 필요합니다.
Unity의 **Window > Package Manager > + > Install package from git URL**에 아래를 넣으세요.

```
https://github.com/Seok-Min-Lee/barcode-scanner.git?path=/Packages/com.bameoki.barcodescanner
```

또는 프로젝트의 `Packages/manifest.json`에 직접 적어도 됩니다.

```json
"com.bameoki.barcodescanner": "https://github.com/Seok-Min-Lee/barcode-scanner.git?path=/Packages/com.bameoki.barcodescanner"
```

> 쓰는 쪽 프로젝트에 NuGetForUnity 등으로 ZXing.Net을 따로 설치하면 어셈블리가 두 벌이 되어
> "Multiple precompiled assemblies with the same name" 에러가 납니다. 둘 중 하나만 두세요.

## 사용

`WebCamSource` + `BarcodeScannerController`를 같은 GameObject에 붙이면 동작합니다.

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

컴포넌트별 역할, 인식 포맷 선택, 결과 거르기(ISBN 등), 중복 억제, 안드로이드/iOS 주의사항은
[패키지 README](Packages/com.bameoki.barcodescanner/README.md)에 있습니다.

## 문서

| | |
|---|---|
| [`Docs/BarcodeScanner.md`](Docs/BarcodeScanner.md) | 정리 노트 — 무엇을 왜 그렇게 만들었는지 |
| [`Docs/HANDOFF.md`](Docs/HANDOFF.md) | 남은 작업 체크리스트 |

## 리포 구성

이 리포는 패키지와 검증용 프로젝트를 함께 담고 있습니다. 패키지만 필요하다면 위 설치 URL만
쓰면 되고, `Assets/`는 받지 않아도 됩니다.

```
Packages/com.bameoki.barcodescanner/   패키지 본체
Assets/                                검증용 프로젝트 (씬, 빌드 스크립트)
Docs/                                  문서
```
