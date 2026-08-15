# 인수인계 — 다음 세션에서 할 일

**작성:** 2026-08-16
**갱신:** 2026-08-16 — 프로젝트명 변경과 git 정리 완료. 남은 건 **실기기 검증**과 **앱 배선**입니다.

이 문서는 **남은 작업 목록**입니다. 무엇을 왜 그렇게 만들었는지는 `Docs/BarcodeScanner.md`에
있습니다. 그쪽이 본문이고 이 문서는 체크리스트입니다.

---

## 0. 지금 상태 요약

| | |
|---|---|
| 패키지 | `Packages/com.bameoki.barcodescanner` 0.1.0 — 분리 완료, 알려진 결함 0 |
| 컴파일 | 6개 구성 통과 (Runtime 2 · Editor 2 · 프로젝트 에디터 스크립트 2) |
| 실기기 | `c4`·`c8`·`c9` 통과(08-15). **`c1`–`c3`·`c5`·`c6`·`c7`·`D2` 남음** |
| git | 프로젝트 전체 커밋·푸시 완료 |
| 앱 | **`AladinBookSearch`가 씬에 없음. ISBN → 알라딘 조회 미배선** |

**현재 경로:** `D:\Dev\Unity\barcode-scanner` (아래에서 `<프로젝트>`로 표기)
**리모트:** `https://github.com/Seok-Min-Lee/barcode-scanner.git` (branch `main`)
**정리 노트 아티팩트:** https://claude.ai/code/artifact/8644df05-4d4d-440f-87d3-038ae1b78760

**남은 일은 3장과 4장 둘뿐입니다.** 1·2장은 완료 기록이니 넘어가도 됩니다.

---

## 1. 프로젝트명 변경 — 완료 (08-16)

`AladinTest` → `barcode-scanner`. 경로에 묶여 있어 따라오지 않던 것들을 모두 옮겼습니다.

| | 처리 |
|---|---|
| 폴더 | `D:\Dev\Unity\AladinTest` → `D:\Dev\Unity\barcode-scanner` |
| 대화 메모리 | `D--Dev-Unity-AladinTest\memory\` → `D--Dev-Unity-barcode-scanner\memory\` 복사 |
| `productName` | `AladinTest` → `BarcodeScanner` |
| `companyName` | `DefaultCompany` → `BameokiLab` |
| `applicationIdentifier` (Android) | `com.AladinTest.BarcodeScanner` → `com.BameokiLab.BarcodeScanner` |
| `metroPackageName` · `metroApplicationDescription` | `AladinTest` → `BarcodeScanner` |
| 잔재 삭제 | `AladinTest.sln`, `Temp_compile_check.log` |

> **패키지 이름은 안 건드렸습니다.** `com.bameoki.barcodescanner`는 프로젝트명과 무관합니다.

> **`applicationIdentifier`가 바뀌었으므로 기기에 새 앱으로 깔립니다.** 권한이 초기 상태가
> 되어 `c1`–`c3`을 앱 데이터 삭제 없이 바로 검증할 수 있습니다. 대신 **기존
> `com.AladinTest.BarcodeScanner` 앱은 기기에 따로 남으니 지우세요.**
>
> ```
> adb uninstall com.AladinTest.BarcodeScanner
> ```

### 다음에 또 프로젝트명을 바꾼다면 — 메모리 경로 규칙

메모리는 **프로젝트 경로를 키로** 저장됩니다. 키 규칙은
`드라이브 + -- + 경로 세그먼트를 -로 연결`입니다.

```
C:\Users\dltjr\.claude\projects\D--Dev-Unity-barcode-scanner\memory\
├── MEMORY.md
└── barcode-scanner-device-test.md
```

폴더를 새 이름으로 복사하지 않으면 **실기기 검증 이력과 판정 조건이 통째로 사라집니다.**

```powershell
Copy-Item -Recurse `
  "C:\Users\dltjr\.claude\projects\D--Dev-Unity-barcode-scanner" `
  "C:\Users\dltjr\.claude\projects\D--Dev-Unity-<새이름>"
```

---

## 2. git 마무리 — 완료 (08-16)

프로젝트 전체(213개)를 커밋하고 푸시했습니다. 함께 처리한 것:

| | 처리 |
|---|---|
| `.gitattributes` | 신규 추가 — **첫 커밋에 포함시킴** |
| `Assets/Packages/` + `.meta` | 삭제 (NuGetForUnity를 걷어낸 빈 폴더) |
| 루트 `README.md` | 패키지 설명·설치 URL 작성 |
| 패키지 `README.md` | 설치 URL 절 추가 |

`.gitattributes`가 첫 커밋에 들어간 이유 — `core.autocrlf = true`인데 이게 없으면 Unity가 LF로
쓰는 `.meta`와 YAML이 체크아웃 때 CRLF로 바뀌었다가 Unity가 다시 저장하며 **손대지 않은
파일에 diff가 계속 생깁니다.** 첫 커밋을 놓쳤다면 전체 재정규화 커밋이 필요했습니다.

`.gitignore`는 표준 Unity 것이고 동작을 확인했습니다 — `Library/`·`Temp/`·`obj/`·`Logs/`·
`Builds/`(APK 129MB) 제외, `zxing.dll`·`.meta`·`build.gradle`·씬·`ProjectSettings/`는 추적.
**손댈 필요 없습니다.**

> `Assets/packages.config`는 빈 `<packages></packages>`인 채로 **남겨뒀습니다.**
> NuGetForUnity가 DLL을 복원하지 못하게 막는 장치입니다 — 지우지 마세요.

### 설치 URL

패키지가 리포 루트가 아니라 `?path=`가 필요합니다.

```
https://github.com/Seok-Min-Lee/barcode-scanner.git?path=/Packages/com.bameoki.barcodescanner
```

---

## 3. 남은 실기기 검증

**기기:** `samsung SM-F711N` (시리얼 `R3CR80BFQ2N`)
**adb:** PATH에 없음 →
`C:\Program Files\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`

| | 항목 | 어떻게 해야 판정되는가 |
|---|---|---|
| c1 | 권한 거부 | 첫 실행에서 "거부" → 앱이 멈추지 않고 안내 메시지가 뜨는지 |
| c2 | 권한 영구 거부 | "다시 묻지 않음"에서도 동일하게 빠져나오는지 |
| c3 | 권한 최초 허용 | 허용 직후 바로 프리뷰가 나오는지 (E2 회귀) |
| c5 | 복귀 직후 첫 인식 | **인식 직후 3초 안에** 홈 → 복귀 → 같은 코드. 간격이 벌어지면 쿨다운과 무관해져 판정 불가 |
| c6 | 메모리 | Profiler에서 스캔 중 GC Alloc이 0에 수렴하는지 — logcat에 안 실리므로 스크린샷 필요 |
| c7 | 회전 | 세로/가로 전환 시 프리뷰 비율과 크롭 영역 (E6 수정의 핵심) |
| D2 | 재무장 | 바코드를 **1.5초 이상 가렸다가** 다시 대면 쿨다운이 남아 있어도 즉시 잡히는지 |

> **`c1`–`c3`은 이제 바로 검증할 수 있습니다.** `applicationIdentifier`가
> `com.BameokiLab.BarcodeScanner`로 바뀌어 기기에 **새 앱으로 설치**되므로 권한이 초기
> 상태입니다. 앱 데이터를 지울 필요가 없습니다. 옛 앱은 위 [1장]의 `adb uninstall`로 지우세요.

### 빌드

```
Tools > Barcode Scanner > 검증용 APK 빌드
```

`Assets/Editor/BuildAndroid.cs`가 `Builds/yyMMdd_HHmm.apk`로 굽습니다.
**Development + Autoconnect Profiler**로 고정돼 있습니다 — `c6`이 Profiler 없이는 확인
불가이기 때문입니다. CLI로도 됩니다:

```
Unity.exe -batchmode -nographics -projectPath <프로젝트> -buildTarget Android \
          -executeMethod BuildAndroid.Development -logFile <로그>
```

> **에디터가 프로젝트를 열고 있으면 배치 빌드는 락 때문에 실패합니다.** 에디터를 닫거나
> 위 메뉴로 빌드하세요.

> **이름 변경 후 빌드는 통과를 확인했습니다(08-16).** `productName`·`companyName`·
> `applicationIdentifier` 변경이 빌드를 깨지 않습니다.

> **그래도 검증 전에 새로 빌드해서 설치해야 합니다.** 기기에 깔린 건 여전히 08-14
> 빌드이고, 08-16에 `startOnEnable`이 추가된 데다 앱 ID까지 바뀌었습니다.
> `Builds/`의 최신 APK는 `260813_1818.apk`입니다.

### logcat

```
adb logcat -d -v time -s Unity:V CRASH:V AndroidRuntime:E > logcat.txt
```

> `grep -i 'UPC'`는 `SetupCoroutine`에 걸려 오탐이 12건 나옵니다. `c8`(UPC_E 오인식 0건)을
> 볼 때 주의하세요.

---

## 4. 남은 개발 작업

### 4-1. 앱 배선 (문서 2순위)

`AladinBookSearch`가 **씬에 아예 없습니다**(스크립트 GUID로 씬 전체를 검색해도 안 나옴).
`BarcodeFilter.On Matched`도 비어 있습니다. ISBN → 알라딘 조회까지 이으려면 컴포넌트를
씬에 올리고 `On Matched`에 연결해야 합니다.

### 4-2. 시작 버튼과 `startOnEnable`

`WebCamSource.startOnEnable`은 지금 기본값 `true`입니다. 씬에 스캔 시작 버튼이 없어서
`false`로 두면 앱이 아무것도 못 하기 때문에 그렇게 뒀습니다. **버튼을 붙이는 시점에
`false`로 바꾸고 버튼 `onClick`에 `StartSource()`를 연결하세요.** 패키지로서는 그쪽이
올바른 기본값입니다.

### 4-3. 씬 작업 시 주의

Unity 에디터가 열려 있는 상태에서 `SampleScene.unity`를 외부에서 편집하면 에디터가 저장할 때
덮어씁니다. 씬을 건드리는 작업(4-1, 4-2)은 **에디터에서 직접 하거나, 에디터를 닫고** 하세요.
`ProjectSettings.asset`도 마찬가지입니다.

---

## 5. 문서 관리

같은 내용이 세 곳에 있고 **모두 같은 판이어야 합니다.**

| | 무엇 |
|---|---|
| `Docs/BarcodeScanner.md` | 본문 (마크다운) |
| `Docs/BarcodeScanner.artifact.html` | 아티팩트 원본 |
| 아티팩트 | https://claude.ai/code/artifact/8644df05-4d4d-440f-87d3-038ae1b78760 |

> **아티팩트를 갱신할 때는 반드시 위 URL을 지정하세요.** URL 없이 게시하면 같은 내용의
> 아티팩트가 새로 하나 더 생깁니다. `Docs/BarcodeScanner.artifact.html`을 고친 뒤 그 URL로
> 다시 게시하면 같은 주소가 유지됩니다.

> 이 `HANDOFF.md`는 3중 동기화 대상이 **아닙니다.** 체크리스트라 여기만 고치면 됩니다.

---

## 6. 환경

| | |
|---|---|
| Unity | 6000.3.13f1 — `C:\Program Files\6000.3.13f1` |
| 렌더 파이프라인 | URP 17.3.0 |
| 스크립팅 | IL2CPP / ARM64, minSdk 25, targetSdk 36 |
| ZXing.Net | 0.16.11 (패키지에 `zxing.dll` 동봉) |

### Roslyn 직접 컴파일 (에디터를 안 열고 검증할 때)

```
<Unity>/Data/NetCoreRuntime/dotnet.exe <Unity>/Data/DotNetSdkRoslyn/csc.dll @refs.rsp \
    -define:UNITY_ANDROID -out:out.dll <소스>/*.cs
```

참조 목록에서 두 번 걸렸던 것 — 다시 헤매기 쉽습니다.

- **`WebCamTexture`는 `UnityEngine.AudioModule.dll`에 있습니다.** 이름과 무관해 보이지만
  없으면 `CS1069`가 납니다
- **`UnityEditor.dll`과 `UnityEditor.CoreModule.dll`을 같이 걸면 `CS0433`**(타입 중복)입니다.
  `CoreModule` 하나만 거세요
