# 인수인계 — 다음 세션에서 할 일

**작성:** 2026-08-16
**갱신:** 2026-08-16 — 실기기 검증까지 완료. 남은 건 **앱 배선** 하나입니다.

이 문서는 **남은 작업 목록**입니다. 무엇을 왜 그렇게 만들었는지는 `Docs/BarcodeScanner.md`에
있습니다. 그쪽이 본문이고 이 문서는 체크리스트입니다.

---

## 0. 지금 상태 요약

| | |
|---|---|
| 패키지 | `Packages/com.bameoki.barcodescanner` 0.1.0 — 분리 완료, 알려진 결함 0 |
| 컴파일 | 6개 구성 통과 (Runtime 2 · Editor 2 · 프로젝트 에디터 스크립트 2) |
| 실기기 | **9건 전부 판정 완료.** `c6`만 기준 미달(도달 불가 기준) |
| git | 프로젝트 전체 커밋·푸시 완료 |
| 앱 | **`AladinBookSearch`가 씬에 없음. ISBN → 알라딘 조회 미배선** |

**현재 경로:** `D:\Dev\Unity\barcode-scanner` (아래에서 `<프로젝트>`로 표기)
**리모트:** `https://github.com/Seok-Min-Lee/barcode-scanner.git` (branch `main`)
**정리 노트 아티팩트:** https://claude.ai/code/artifact/8644df05-4d4d-440f-87d3-038ae1b78760

**남은 일은 4장 하나뿐입니다.** 1·2·3장은 완료 기록이니 넘어가도 됩니다.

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
| `Assets/Packages/` + `.meta` | `.gitignore`에 추가 (아래 참고) |
| 루트 `README.md` | 패키지 설명·설치 URL 작성 |
| 패키지 `README.md` | 설치 URL 절 추가 |

`.gitattributes`가 첫 커밋에 들어간 이유 — `core.autocrlf = true`인데 이게 없으면 Unity가 LF로
쓰는 `.meta`와 YAML이 체크아웃 때 CRLF로 바뀌었다가 Unity가 다시 저장하며 **손대지 않은
파일에 diff가 계속 생깁니다.** 첫 커밋을 놓쳤다면 전체 재정규화 커밋이 필요했습니다.

`.gitignore`는 표준 Unity 것이고 동작을 확인했습니다 — `Library/`·`Temp/`·`obj/`·`Logs/`·
`Builds/`(APK 129MB) 제외, `zxing.dll`·`.meta`·`build.gradle`·씬·`ProjectSettings/`는 추적.
**손댈 필요 없습니다.**

> **`Assets/Packages/`는 지워도 되살아납니다.** NuGetForUnity가 아직 UPM 패키지로 설치돼
> 있어서(`Packages/manifest.json`) 프로젝트를 열 때마다 그 빈 폴더를 다시 만듭니다. 한 번
> 지웠다가 그대로 돌아온 걸 확인하고, 추적하지 않도록 `.gitignore`에 넣었습니다.
>
> `Assets/packages.config`는 빈 `<packages></packages>`인 채로 **남겨뒀습니다.**
> NuGetForUnity가 DLL을 복원하지 못하게 막는 장치입니다 — 지우지 마세요.
>
> **정리하고 싶다면 `manifest.json`에서 NuGetForUnity를 빼면 됩니다.** `packages.config`가
> 비어 있어 이 패키지로 설치된 건 하나도 없고, `zxing.dll`은 패키지에 동봉돼 있습니다.
> 빼면 빈 폴더도 `packages.config`·`NuGet.config` 방어막도 함께 필요 없어집니다.

### 설치 URL

패키지가 리포 루트가 아니라 `?path=`가 필요합니다.

```
https://github.com/Seok-Min-Lee/barcode-scanner.git?path=/Packages/com.bameoki.barcodescanner
```

---

## 3. 실기기 검증 — 완료 (08-16)

**9개 항목 전부 판정됐습니다.** 전 세션 통틀어 예외 0건입니다.

| | 항목 | 결과 |
|---|---|---|
| c1 | 권한 거부 | 통과 (`F1` 수정 후) |
| c2 | 권한 영구 거부 | 통과 |
| c3 | 권한 최초 허용 | 통과 |
| c4 | pause/resume | 통과 (08-15) |
| c5 | 복귀 직후 첫 인식 | 통과 |
| c6 | 메모리 | **기준 미달** — 3배 개선했으나 "0에 수렴"은 도달 불가 |
| c7 | 회전 | 비율 통과 / 가이드는 `F2`로 수정 |
| c8 | UPC_E 오인식 | 통과 (08-15) |
| c9 | 중복 억제 | 통과 (08-15) |
| D2 | 재무장 | 통과 |

검증 중 결함 3건이 나와 모두 고쳤습니다. 자세한 원인과 수치는 `Docs/BarcodeScanner.md`의
`F1`–`F3`에 있습니다.

| | 내용 |
|---|---|
| `F1` | 텍스처 없을 때 프리뷰가 흰 판을 그려 안내 문구를 덮음 |
| `F2` | 스캔 가이드가 Canvas 기준이라 레터박스 축에서 37.5% 과대 표시 |
| `F3` | `AutoRotate`가 스캔당 할당을 3배로 불림 (1.2MB → 415KB) |

`c6`만 기준을 못 채웠는데, **기준 자체가 도달 불가능한 값을 요구**하고 있었습니다. 남은
415 KB는 ZXing 내부라 포크 없이는 제거할 수 없습니다. 문서의 "스캔당 0바이트" 주장도 함께
정정했습니다 — 그건 패키지 버퍼에만 해당하는 이야기였습니다.

### 다시 검증할 일이 생기면

**기기:** `samsung SM-F711N` (시리얼 `R3CR80BFQ2N`)
**adb:** PATH에 없음 →
`C:\Program Files\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`

```
Tools > Barcode Scanner > 검증용 APK 빌드
```

`Assets/Editor/BuildAndroid.cs`가 `Builds/yyMMdd_HHmm.apk`로 굽습니다. Development +
Autoconnect Profiler 고정입니다. **에디터가 프로젝트를 열고 있으면 배치 빌드는 락 때문에
실패합니다.**

이번에 시간을 많이 잡아먹은 함정들:

- **기기 시계가 호스트보다 3.6초 뒤였습니다.** `logcat -v time`과 호스트 `date`를 직접
  비교하면 인과가 뒤집혀 보입니다. **비교는 로그 안에서만 하세요**
- **`screencap`에 디스플레이 지정이 필요합니다** — 접이식이라 안 하면 PNG 앞에 경고문이 붙어
  파일이 깨집니다. `adb exec-out screencap -p -d 4630947232161729154`
- **회전은 폰을 세워야 걸립니다.** 책 위에 수평으로 든 자세면 가속도계가 방향을 못 정합니다.
  `settings put system user_rotation`은 Unity가 `AutoRotation`이면 무시됩니다
- **쿨다운 판정은 `duplicateSuppressSeconds`를 30으로 올려서 하세요.** 기본 3초로는
  「미스 ≥ 1.5초」와 「재인식 < 3초」를 손으로 동시에 맞출 수 없습니다(4회 시도 전부 판정 불가).
  **끝나면 3으로 되돌릴 것**
- **Profiler는 스캔이 도는 프레임을 골라야 합니다.** 21프레임에 1번뿐이라, 엉뚱한 프레임은
  `GC Alloc 0 B`로 나와 통과처럼 보입니다. `ScanLoop` 항목이 보이는지 확인하세요
- 권한 상태는 `adb shell pm clear com.BameokiLab.BarcodeScanner`로 초기화

---

## 4. 남은 작업 — 앱 배선

**이제 이것 하나만 남았습니다.**

### 4-1. `AladinBookSearch` 배선

`AladinBookSearch`가 **씬에 아예 없습니다**(스크립트 GUID로 씬 전체를 검색해도 안 나옴).
`BarcodeFilter.On Matched`도 비어 있습니다. ISBN → 알라딘 조회까지 이으려면 컴포넌트를
씬에 올리고 `On Matched`에 연결해야 합니다.

### 4-2. 시작 버튼과 `startOnEnable`

`WebCamSource.startOnEnable`은 지금 기본값 `true`입니다. 씬에 스캔 시작 버튼이 없어서
`false`로 두면 앱이 아무것도 못 하기 때문에 그렇게 뒀습니다. **버튼을 붙이는 시점에
`false`로 바꾸고 버튼 `onClick`에 `StartSource()`를 연결하세요.** 패키지로서는 그쪽이
올바른 기본값입니다.

### 4-3. 씬 작업 시 주의

Unity 에디터가 열려 있는 상태에서 `SampleScene.unity`나 `ProjectSettings.asset`을 외부에서
편집하면 에디터가 저장할 때 덮어씁니다. 씬을 건드리는 작업은 **에디터에서 직접 하거나,
에디터를 닫고** 하세요.

> **`ScanRegionGuide`는 `CameraPreview`의 자식이어야 합니다**(`F2`). Canvas 바로 아래로
> 옮기면 가이드가 실제 스캔 영역과 어긋납니다.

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
