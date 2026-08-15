# BarcodeScanner 정리 노트

**최종 갱신:** 2026-08-16 (패키지 마감 3건 — 자동 시작 토글, iOS 검증기, CHANGELOG·LICENSE)
**패키지:** `Packages/com.bameoki.barcodescanner` (`com.bameoki.barcodescanner` 0.1.0)
**네임스페이스:** `Bameoki.BarcodeScanner`
**환경:** Unity 6000.3.13f1 / URP 17.3.0 / C# 9 / ZXing.Net 0.16.11

> **다음 세션에서 이어서 작업한다면 `Docs/HANDOFF.md`부터 보세요.** 이 문서는 왜 그렇게
> 되어 있는지를 다루고, 그쪽은 남은 작업 체크리스트입니다. 프로젝트명을 바꿀 때 따라오지
> 않는 것들(특히 대화 메모리)도 거기 정리돼 있습니다.

실기기에서 문제가 되던 라이프사이클·권한·메모리 버그를 수정하고, 이 컴포넌트를 재사용 가능한
UPM 패키지로 분리했습니다. 마지막으로 남아 있던 중복 억제 결함 2건까지 정리해, 이제 알려진
결함은 없습니다. 2026-08-15 실기기 1차 검증에서 핵심 결함이던 중복 억제(`c9`)를 포함해 3건이
통과했고, 6건이 남았습니다.

| | 건수 | |
|---|---|---|
| 수정 완료 | 10 | 컴파일 3조합 · 빌드 통과 |
| 실기기 통과 | 3 | `c4` · `c8` · `c9` — 08-15 |
| 실기기 검증 대기 | 6 | 권한 3건 + `c5` · `c6` · `c7` |
| 알려진 결함 | 0 | 중복 억제 2건 해결됨 |

---

## 1. 수정한 내용

`E1`–`E5`는 단일 파일 `Assets/Scripts/BarcodeScanner.cs` 시절에 고친 것이고, `E6`–`E8`은
패키지로 분리하는 과정에서 나온 것입니다. E1–E5의 코드는 지금 `WebCamSource`와
`BarcodeScannerController`로 나뉘어 들어가 있습니다 — 어디로 갔는지는 [2장](#2-패키지-구조)의
대응표에 있습니다. `D1`·`D2`는 08-13 실기기 검증에서 발견해 원인만 적어두었던 중복 억제
결함으로, 이번에 고쳤습니다.

### E1. 권한 거부 시 무한 대기

**증상** — 카메라 권한 다이얼로그에서 "거부" 또는 "다시 묻지 않음"을 선택하면 앱이 아무 반응 없이 멈춤.

**원인** — `while (!Permission.HasUserAuthorizedPermission(...)) yield return null;` 로 폴링했는데,
거부하면 이 값이 영원히 `false`라 코루틴이 빠져나올 수 없었음.

**조치** — `PermissionCallbacks`로 교체. 허용·거부 양쪽 다 콜백으로 종료됩니다.

```csharp
PermissionCallbacks callbacks = new PermissionCallbacks();
callbacks.PermissionGranted += _ => resolved = true;
callbacks.PermissionDenied  += _ => resolved = true;
Permission.RequestUserPermission(Permission.Camera, callbacks);

// 권한 다이얼로그로 앱이 일시정지됐다 복귀하며 콜백을 놓치는 사례가 있어
// 허용된 경우는 폴링으로도 한 번 더 확인
while (!resolved && !Permission.HasUserAuthorizedPermission(Permission.Camera))
{
    yield return null;
}
```

> `PermissionDeniedAndDontAskAgain`은 Unity 6에서 deprecated입니다. 해당 상황도
> `PermissionDenied`로 들어오므로 별도 구독하지 않았습니다.

### E2. 권한 승인 직후 카메라 목록이 비어 있는 문제

**증상** — 권한을 처음 허용한 실행에서 항상 "카메라를 찾을 수 없습니다"가 뜸. 앱을 껐다 켜면 정상 동작.

**원인** — 안드로이드에서 권한이 막 허용된 직후 몇 프레임 동안 `WebCamTexture.devices`가
비어 있는데, 곧장 실패 처리하고 있었음.

**조치** — `deviceDiscoveryTimeout`(Inspector 노출, 기본 3초) 동안 목록이 채워지길 기다린 뒤 판정.

### E3. 스캔당 수 MB 할당

**증상** — 스캔 중 GC 스파이크. 고해상도 기기에서 메모리 압박.

**원인** — 디코딩 시도마다 배열 3개를 새로 만들고 있었음. 1920×1080 기준:

| 배열 | 크기 |
|---|---|
| `GetPixels32()` 반환 `Color32[]` | 약 8.3 MB |
| 크롭용 `Color32[]` (0.85×0.35 영역) | 약 2.5 MB |
| RGBA 변환 `byte[]` | 약 2.5 MB |

**조치**

- `GetPixels32()` → `GetPixels32(frameBuffer)` 오버로드로 전환, 버퍼 재사용
- **크롭용 중간 버퍼를 제거.** 원본 `Color32[]`를 한 번 pin하고 행 단위로 `rgbaBuffer`에
  직접 `Marshal.Copy` → 전체 복사가 한 번 줄었음
- `rgbaBuffer`도 재사용

정상 상태(해상도·스캔 영역 고정)에서 **스캔당 할당 0바이트**입니다.

> **주의** — `rgbaBuffer`는 길이가 정확히 다를 때만 재할당합니다. ZXing의 `RGBLuminanceSource`가
> `width*height*4`보다 **긴** 버퍼의 뒷부분을 무시해 준다는 보장이 없어서, "더 크면 그냥 재사용"
> 최적화는 일부러 하지 않았습니다. 해상도나 스캔 영역이 바뀔 때만 재할당되므로 실질 비용은 없습니다.

`Color32`가 r,g,b,a 4바이트 블리터블 구조체라 픽셀 배열을 그대로 RGBA32 바이트로 재해석할 수
있다는 점이 이 최적화의 전제입니다.

### E4. 앱 백그라운드 복귀 시 프리뷰 정지

**증상** — 홈 버튼으로 나갔다 돌아오면 프리뷰가 멈춘 채로 남고 스캔이 안 됨.

**원인** — 안드로이드가 백그라운드 진입 시 카메라 핸들을 회수하는데 대응 코드가 없었음.

**조치** — `OnApplicationPause`에서 카메라를 완전히 닫고, 복귀 시 새 `WebCamTexture`로 다시 엽니다.
재개보다 재생성이 확실합니다.

### E5. `OnDisable` 처리 없음

**증상** — 컴포넌트를 비활성화해도 카메라가 계속 돌아 배터리를 먹고, 기기의 카메라 사용
표시등이 켜진 채로 남음.

**조치** — `OnDisable`에서 카메라를 닫고, `OnEnable`에서 이어서 재개.

---

### 패키지화 과정에서 나온 것

### E6. 회전 시 프리뷰 종횡비가 어긋남

**증상** — 세로 모드에서 프리뷰가 늘어나 보임. 검증 항목 `c7`이 계속 미확인으로 남아 있어서
드러나지 않았던 버그입니다.

**원인** — 회전 시 비율을 뒤집고 있었습니다.

```csharp
bool isSideways = rotationAngle == 90 || rotationAngle == 270;
previewAspectFitter.aspectRatio = isSideways
    ? (float)height / width      // ← 여기
    : (float)width / height;
```

`AspectRatioFitter`는 **회전을 모른 채 로컬 공간에서** rect 크기를 정합니다. 그런데 텍스처는
그 rect에 늘려 그려지므로, 왜곡이 없으려면 회전 전 rect 비율이 텍스처 비율(`width/height`)과
같아야 합니다.

| rotation 90, 텍스처 1920×1080, 화면 1080×1920 | 로컬 rect | 회전 후 화면 |
|---|---|---|
| 기존 — `h/w` = 0.5625 | 1080×1920 | 1920×1080, **3.16배 왜곡** |
| 수정 — `w/h` = 1.778 | 1920×1080 | 1080×1920, 정확 |

같은 "뒤집기" 발상이 `CropToRgbaBuffer()`에서는 **맞습니다** — 거기서 `scanRegion` 비율은
화면 기준이고 프레임은 회전 전이라 뒤집는 게 정답입니다. 그 논리를 프리뷰로 옮기면서
좌표계가 다르다는 점이 빠졌습니다.

**조치** — `AspectRatioFitter`로는 풀 수 없습니다. 회전 후 화면에서 차지할 박스를 기준으로
잡아야 하는데 그 컴포넌트가 회전을 모르기 때문입니다. `WebCamPreview`가 rect를 직접 계산하고,
RawImage에 붙어 있는 `AspectRatioFitter`는 자동으로 끕니다.

변경 감지에 **부모 크기**도 추가했습니다. 기존에는 텍스처의 해상도·회전만 봐서, 기기를 돌려도
텍스처 값이 그대로면 갱신되지 않았습니다.

### E7. androidlib에 namespace가 없어 Gradle 실패

**증상**

```
A problem occurred configuring project ':unityLibrary:BarcodeScanner.androidlib'.
> Namespace not specified. Specify a namespace in the module's build file
```

**원인** — Unity가 `.androidlib`용 `build.gradle`을 자동 생성하는데 거기에 `namespace`가 빠져
있고, AGP 8은 이를 필수로 요구합니다.

**조치** — `build.gradle`을 패키지에 직접 넣었습니다 — 그 파일이 있으면 Unity는 생성하지 않고
그대로 복사합니다.

- `namespace 'com.bameoki.barcodescanner'` 추가
- `minSdk`를 25 → 21로. 라이브러리 minSdk가 앱보다 높으면 매니페스트 병합에서 에러가 납니다
- `targetSdk` 제거 — 라이브러리 모듈에서는 무시되고 AGP 8에서 deprecation 경고를 냅니다

> **유지보수 부담** — `compileSdk 36` / `buildToolsVersion 36.0.0`이 이 파일에 고정됩니다.
> Android SDK를 올리면 같이 손봐야 합니다.

### E8. UPC_E 오인식이 중복 억제를 무력화

**증상** — 실기기 로그에서 같은 대상을 비추는 동안 매번 다른 UPC_E 코드가 나왔습니다 —
`01240039`, `14522666`, `18814675`, `19022871`…

| 포맷 | 횟수 | 판정 |
|---|---|---|
| EAN_13 (ISBN) | 3 | 정상 |
| **UPC_E** | 8 | **전부 다른 값 — 오인식** |
| CODE_39 | 2 | `KY041602`, 책에 실제로 있음 |
| EAN_8 | 1 | 오인식으로 보임 |

**원인** — 흔한 1D 포맷 8종을 전부 켜 둔 채 `TryHarder`를 쓰고 있었습니다. UPC_E나 EAN_8처럼
짧은 규격은 노이즈에서도 잘 "읽힙니다". 오인식이 뜰 때마다 `consecutiveMisses = 0`과
`lastFiredCode` 갱신이 일어나 **중복 억제가 통째로 무너집니다.**

**조치** — 포맷 선택과 결과 필터를 인스펙터 설정으로 뺐습니다. 기본값은 `Ean13` 하나입니다.
하드코딩이던 `TryGetIsbn13`은 `BarcodeFilter`의 규칙으로 바뀌었습니다.

| 항목 | 기본값 | 의미 |
|---|---|---|
| `Formats` | `Ean13` | 이 포맷만 통과 |
| `Prefixes` | `978`, `979` | 하나로 시작하면 통과 |
| `Suffixes` | (없음) | 하나로 끝나면 통과 |
| `Exact Length` | `13` | `0`이면 검사 안 함 |
| `Digits Only` | `true` | 숫자로만 |

> **현재 씬 설정** — `SampleScene`의 `formats`는 `33` = `Ean13 | Code39`로, 테스트하던 책의
> `CODE_39 KY041602`도 함께 읽도록 켜져 있습니다. 예전 같으면 이 조합이 곧 `D1`(단일 슬롯)을
> 되살렸겠지만, 쿨다운이 코드별로 분리되면서 이제 안전합니다.

---

### 중복 억제 결함 2건

2026-08-13 실기기 검증에서 30초 쿨다운이 5.2초 만에 재발동한 건의 원인입니다. 패키지화와
섞이지 않도록 그때는 동작 그대로 옮겨만 뒀고, `E8`로 오인식이 걷힌 뒤 원인이 깨끗하게
분리되어 이번에 고쳤습니다.

### D1. `lastFiredCode`가 슬롯 하나뿐

**증상** — 한 대상에 바코드가 둘 이상 붙어 있으면(테스트한 책은 EAN_13 + CODE_39 `KY041602`)
번갈아 잡히면서 서로의 쿨다운을 무효화합니다. `lastFiredCode`가 상대 코드로 덮이는 순간
이쪽 코드는 "처음 보는 코드"가 되어 즉시 다시 발행됩니다.

**조치** — 슬롯 하나를 코드별 사전으로 교체했습니다. 쿨다운이 코드마다 따로 흐르므로 사이에
다른 코드가 끼어들어도 억제가 유지됩니다.

```csharp
private readonly Dictionary<string, float> lastFiredTimes = new Dictionary<string, float>();

bool known = lastFiredTimes.TryGetValue(code, out float firedAt);
if (known && now - firedAt < duplicateSuppressSeconds)
{
    return;
}
```

사전이 무한히 자라지 않도록 정리 경로를 둘 뒀습니다.

- **미스 구간**(`D2`) — 아무것도 안 보이면 전체를 비웁니다. 실사용에서는 이쪽이 거의 전부를 처리합니다
- **임계치 정리** — 항목이 32개를 넘으면 *새 코드를 넣기 직전에만* 만료된 것들을 걷어냅니다.
  바코드가 계속 보여서 미스 구간이 한 번도 오지 않는 세션을 위한 보험입니다

> **할당** — 제거 대상 키는 재사용 `List<string>`에 모읍니다 — `Dictionary`는 순회 도중 제거가
> 안 되기 때문입니다. `Dictionary`와 `List` 모두 `foreach`가 struct 열거자로 바인딩되어 박싱이
> 없고, 애초에 32개를 넘겨야 도는 경로라 `E3`의 "스캔당 0바이트"는 그대로입니다.

### D2. `missFramesToRearm` 기본값 2가 너무 짧음

**증상** — 블러 두 프레임만으로 쿨다운이 풀립니다. `scanInterval`이 0.35초라 실제로는 0.7초면
리셋되는 셈입니다.

**조치** — 프레임 수 대신 **경과 시간** 기준으로 바꿨습니다. `missFramesToRearm`(int, 2) →
`missSecondsToRearm`(float, 1.5).

```csharp
if (missStreakStartTime < 0f)
{
    missStreakStartTime = Time.time;
}

if (Time.time - missStreakStartTime >= missSecondsToRearm)
{
    ClearCooldowns();
}
```

프레임 수를 세면 `scanInterval`을 만질 때마다 실제 대기 시간이 같이 흔들립니다. 시간 기준은
그 결합을 끊습니다 — 0.35초 간격에서 1.5초는 미스 약 4회에 해당하지만, 간격을 바꿔도 체감
대기는 1.5초 그대로입니다.

> **필드 이름과 단위가 바뀝니다** — 씬의 직렬화 값 `missFramesToRearm: 2`는
> `missSecondsToRearm: 1.5`로 교체했습니다. `FormerlySerializedAs`는 일부러 쓰지
> 않았습니다 — 단위가 프레임에서 초로 바뀌었으므로 옛 값 2를 그대로 승계하면 "2초"라는
> 다른 뜻이 됩니다.

---

### 함께 처리한 부수 항목

- `ApplyScanRegionGuide()`를 `Start` → `Awake`로 이동 — `OnEnable`이 초기화를 걸기 전에 끝나야 해서
- 초기화 진행 여부를 `Coroutine` 핸들 대신 `bool initializing` 플래그로 관리
- 카메라를 닫을 때 중복 억제 상태 초기화 — 복귀 직후 첫 인식이 이전 세션의 쿨다운에 씹히지 않도록
- 프리뷰 강제 의존 제거 — 기존에는 `cameraPreview`가 없으면 `BeginCamera()`가 아예 실패했습니다.
  이제 프리뷰 없이도 스캔이 돕니다
- `zxing.dll`이 Roslyn 애널라이저로 오판되던 경고 해소 — 플러그인 메타의 `Editor: enabled: 0`이
  원인으로 보이며, `1`로 바꾸고 `NuGetForUnity` 라벨도 제거했습니다

> **Coroutine 핸들 함정** — 에디터처럼 디바이스가 즉시 잡히는 환경에서는 초기화 코루틴이 첫
> `yield` 없이 동기 완료됩니다. 그러면 코루틴 안에서 핸들을 `null`로 비운 직후
> `StartCoroutine()`의 반환값이 그 필드를 다시 덮어써서, 끝난 코루틴의 핸들이 남아 "아직
> 초기화 중"으로 오판하게 됩니다. 플래그 방식은 `StartCoroutine()` 호출 **전에** 세우므로
> 이 순서 문제가 없습니다.

---

## 2. 패키지 구조

단일 파일이 **카메라 수명주기 + 권한 + 프리뷰 변환 + 크롭 + ZXing 디코딩 + ISBN 판별 +
중복 억제 + TMP UI 출력**을 전부 담당하고 있었습니다. 책임별로 나누고 UPM 로컬 패키지로
옮겼습니다.

```
Packages/com.bameoki.barcodescanner/
├── package.json            # unity 6000.3, deps: com.unity.ugui
├── README.md
├── CHANGELOG.md
├── LICENSE.md              # MIT (동봉한 ZXing.Net은 Apache-2.0)
├── Third Party Notices.md  # ZXing.Net Apache-2.0
├── Editor/
│   ├── Bameoki.BarcodeScanner.Editor.asmdef
│   └── CameraUsageDescriptionCheck.cs  # iOS 빌드 전 권한 문구 검사
└── Runtime/
    ├── Bameoki.BarcodeScanner.asmdef
    ├── BarcodeScanResult.cs        # struct + ScannerStatus enum
    ├── BarcodeFormats.cs           # [Flags] 마스크 + ZXing 변환
    ├── WebCamSource.cs             # 권한 / 디바이스 / 수명주기
    ├── BarcodeScannerController.cs # 크롭 / 디코딩 / 중복 억제
    ├── WebCamPreview.cs            # RawImage 회전·미러·크기
    ├── BarcodeFilter.cs            # 포맷·접두·접미·길이 규칙
    ├── BarcodeScannerStatusText.cs # 한국어 문구는 전부 여기
    └── Plugins/
        ├── zxing.dll
        └── Android/BarcodeScanner.androidlib/
```

### 책임 대응표

| 지금 | 하는 일 | 원래 있던 자리 |
|---|---|---|
| `WebCamSource` | 권한, 디바이스 선택, Play/Stop, 일시정지 복귀 | `InitializeCamera` / `BeginCamera` / `EndCamera` |
| `BarcodeScannerController` | 스캔 루프, 크롭, 디코딩, 중복 억제 | `ScanLoop` / `CropToRgbaBuffer` / `HandleDecoded` |
| `WebCamPreview` | RawImage 회전·미러 동기화, rect 크기 계산 | `SyncPreviewToTextureIfChanged` / `ApplyPreviewTransform` |
| `BarcodeFilter` | 포맷·접두·접미·길이·숫자 규칙 | `TryGetIsbn13` (하드코딩이었음) |
| `BarcodeScannerStatusText` | 상태·결과를 TMP와 콘솔로 | `SetResult` |

`WebCamSource`는 일시정지마다 `WebCamTexture`를 새로 만들기 때문에 프로퍼티만으로는
부족합니다. `event Action<WebCamTexture> TextureChanged`로 알리고, **null 통지를 Destroy 하기
전에** 보내 구독자가 파괴된 텍스처를 붙들지 않게 합니다.

### 상태 관리

E4·E5를 처리하려면 "사용자가 원하는 상태"와 "카메라의 실제 상태"를 구분해야 했습니다.
이 필드들은 전부 `WebCamSource`에 있습니다.

| 필드 | 의미 | 바뀌는 시점 |
|---|---|---|
| `wantsCamera` | 사용자가 스캔을 원하는가 | `StartSource()` / `StopSource()` **에서만** |
| `IsRunning` (public) | 카메라가 실제로 도는 중인가 | 일시정지·비활성으로도 바뀜 |
| `cameraReady` | 권한/디바이스 확인 완료 | 초기화 성공 시 |
| `initializing` | 초기화 코루틴 진행 중 | 초기화 시작·종료 |
| `applicationPaused` | 앱이 백그라운드인가 | `OnApplicationPause` |

`Close()`는 `wantsCamera`를 건드리지 않습니다. 그래서 같은 함수로 "사용자의 중단"과 "일시적
중단"을 모두 처리하면서도 복귀 시 자동 재개 여부를 정확히 구분합니다.

> **권한 거부 이벤트 — 완료** — 계획으로 남겨뒀던 항목입니다. `WebCamSource.StatusChanged`가
> `ScannerStatus.PermissionDenied`를 던지므로 "설정으로 이동" 버튼을 붙일 수 있습니다.
> 한국어 문구는 코어에서 빠져 `BarcodeScannerStatusText`로 갔습니다.

---

## 3. 검증 상태

### 통과: 컴파일 (3개 구성)

`#if UNITY_ANDROID && !UNITY_EDITOR` 블록은 에디터에서 컴파일되지 않아 오타가 빌드 시점까지
안 잡힙니다. Unity 내장 Roslyn으로 직접 컴파일해 확인합니다.

| 대상 | define | 결과 |
|---|---|---|
| 패키지 Runtime | `UNITY_EDITOR;UNITY_ANDROID` | 통과 |
| 패키지 Runtime | `UNITY_ANDROID` (PermissionCallbacks 포함) | 통과 |
| 패키지 Editor | `UNITY_EDITOR;UNITY_IOS` | 통과 |
| 패키지 Editor | `UNITY_EDITOR;UNITY_ANDROID` | 통과 |
| `BarcodeScannerSceneSetup.cs` | `UNITY_EDITOR;UNITY_ANDROID` | 통과 |
| `BuildAndroid.cs` | `UNITY_EDITOR;UNITY_ANDROID` | 통과 |

```sh
CSC="<Unity>/Data/NetCoreRuntime/dotnet.exe <Unity>/Data/DotNetSdkRoslyn/csc.dll"

# refs.rsp 의 참조 목록 중 바뀐 것
-r:"<Pkg>/Runtime/Plugins/zxing.dll"          # Assets/Packages/ 에서 이동
-r:"<Project>/Library/ScriptAssemblies/UnityEngine.UI.dll"
-r:"<Project>/Library/ScriptAssemblies/Unity.TextMeshPro.dll"

$CSC @refs.rsp -define:UNITY_EDITOR\;UNITY_ANDROID -out:editor.dll -nowarn:0649
$CSC @refs.rsp -define:UNITY_ANDROID            -out:android.dll -nowarn:0649
```

`D1`·`D2` 수정 후 3개 전부 다시 돌렸습니다. 세 번째는 방금 빌드한 패키지 어셈블리를
참조하도록 바꿔 돌려서, 바뀐 API에 대해서도 통과하는 것을 확인했습니다. 08-16의 자동 시작
토글과 iOS 검증기 추가 후에도 6개 전부 다시 돌렸습니다.

> **참조 목록에서 두 번 걸린 것** — 매번 다시 헤매기 쉬운 부분입니다.
>
> - **`WebCamTexture`는 `UnityEngine.AudioModule.dll`에 있습니다.** 이름과 무관해 보이지만
>   `CS1069`가 그 어셈블리를 지목합니다. 없으면 `WebCamSource`·`WebCamPreview`·
>   `BarcodeScannerController`가 전부 못 넘어갑니다
> - **`UnityEditor.dll`과 `UnityEditor.CoreModule.dll`을 같이 걸면 `CS0433`**(`MenuItem`,
>   `IPreprocessBuildWithReport` 등이 양쪽에 중복)입니다. `CoreModule` 하나만 거세요.
>   코드 문제가 아니라 참조 구성 문제입니다

### 통과: 안드로이드 빌드와 매니페스트 병합

E7 수정 후 3회 연속 성공했습니다. 최종 매니페스트에 아래가 들어갔고 런처 액티비티는
하나만 남았습니다.

```xml
<uses-permission android:name="android.permission.CAMERA" />
<uses-feature android:name="android.hardware.camera" android:required="false" />
<uses-feature android:name="android.hardware.camera.autofocus" android:required="false" />
```

확인 위치: `Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/intermediates/merged_manifests/`.
실기기에서 `PermissionDenied`가 뜨지 않은 것으로 기능적으로도 확인됐습니다.

### 통과: 실기기 1차 (2026-08-15)

`SM-F711N`에서 22:30:53–22:32:10, 약 77초 세션. 인식 11건, **예외·에러 0건**.

> **어느 바이너리인가** — 이 세션은 08-14 15:26에 설치된 APK로 돌았습니다(`lastUpdateTime`
> 기준). 런타임 소스의 마지막 수정이 08-14 12:45이고 그 APK가 15:17에 구워졌으므로
> 현재 소스와 동작상 같은 판입니다. 아래 결과 자체가 D1·E8이 그 바이너리에 들어 있음을
> 보여줍니다.

| 시각 | 결과 |
|---|---|
| 22:31:09.482 | CODE_39 `KY041602` |
| 22:31:12.948 | ISBN `9791139729771` |
| 22:31:16.247 | ISBN `9791139729771` |
| 22:31:18.812 | CODE_39 `KY041602` |
| 22:31:25.408 | CODE_39 `KY041602` |
| 22:31:27.243 | CODE_39 `KY041595` ← 새 코드 |
| 22:31:28.703 | CODE_39 `KY041602` |
| 22:31:30.536 | CODE_39 `KY041595` |
| 22:31:35.299 | ISBN `9791170874416` ← 새 책 |
| *22:31:41.4 → 49.9* | *홈 이탈 / 복귀* |
| 22:31:53.925 | CODE_39 `KY041602` |
| 22:32:01.616 | ISBN `9791139729771` |

**`c9` 중복 억제(D1) — 통과.** 같은 코드의 재발동 간격이 한 번도 3초 밑으로 내려가지
않습니다.

| 코드 | 간격 |
|---|---|
| `9791139729771` 12.948 → 16.247 | 3.299초 |
| `KY041602` 25.408 → 28.703 | 3.295초 |
| `KY041595` 27.243 → 30.536 | 3.293초 |

결정적인 건 **다른 코드가 사이에 끼어든 구간**입니다. 22:31:27.243 `KY041595` 직후 1.46초
만에 `KY041602`가 나오는데, `KY041602` 자신의 직전 발행(25.408)과는 정확히 3.295초
간격입니다. 08-13에 쿨다운이 깨진 원인이 바로 이 교차 패턴이었습니다. 이번엔 코드가 3종
섞였는데도 전부 독립적으로 흘렀습니다. 간격이 3.29~3.30초에 몰린 것도 정합적입니다 —
3초가 지난 뒤 첫 스캔 틱에서 발행되므로 `scanInterval` 0.35초 이내의 초과분이 붙습니다.

**`c8` 오인식 — 통과.** 전 세션 UPC_E·EAN_8 **0건**(08-13에는 UPC_E 8건 + EAN_8 1건).
발행된 EAN_13 2개 모두 979 접두 + 13자리를 통과한 정상 값입니다.

**`c4` 백그라운드 왕복 — 통과.** 에러 없이 닫고 다시 열렸으며, 복귀 2.7초 만에 재인식.

```
22:31:41.479  Camera2: Close. / Stop preview.
22:31:41.831  Camera2: CameraDevice closed.
22:31:49.991  onResume
22:31:50.974  Camera2: CameraDevice opened.
22:31:51.238  Camera2: CaptureSession is configured.
22:31:53.925  [BarcodeScanner] 바코드 인식(CODE_39): KY041602
```

**해상도 — 의도대로.** 후보 목록에서 `Camera2: FrameSize 1280 x 720 [0.0]`, 점수 0(정확히
일치)으로 선택됐습니다. 씬의 `requestedWidth/Height` 값이 그대로 반영됩니다.

### 미검증: 실기기 (6건)

> **권한 3건은 상태 초기화가 필요합니다** — 현재 기기는 `CAMERA granted=true`(USER_SET)라
> 다이얼로그가 뜨지 않습니다. 앱 데이터를 지워야 `c1`–`c3`을 볼 수 있습니다.

| | 항목 | 확인할 것 |
|---|---|---|
| c1 | 권한 거부 | 처음 실행에서 "거부" 선택 → 앱이 멈추지 않고 안내 메시지가 뜨는지 |
| c2 | 권한 영구 거부 | "다시 묻지 않음" 선택 시에도 동일하게 빠져나오는지 |
| c3 | 권한 최초 허용 | 앱 데이터 삭제 후, 허용 직후 바로 프리뷰가 나오는지 — E2 회귀 |
| c5 | 복귀 직후 첫 인식 | 08-15 세션에서는 복귀 후 첫 인식이 25초 전 코드라 쿨다운과 무관하게 통과해 **판정 불가**. 인식 직후 **3초 안에** 홈 → 복귀 → 같은 코드를 대야 합니다. `Time.time`은 백그라운드 동안 정지하므로 대기 시간이 쿨다운에 쌓이지 않음 |
| c6 | 메모리 | Profiler에서 스캔 중 GC Alloc이 정상 상태 0에 수렴하는지 — logcat에 안 실리므로 스크린샷 필요 |
| c7 | 회전 | 세로/가로 전환 시 프리뷰 비율과 크롭 영역이 맞는지 — E6 수정의 핵심 검증 대상. 08-15 세션은 `1080x2640` 고정이라 회전 이벤트가 없었음 |

> **`D2` 재무장은 아직 확증 전** — `c9`의 D1 쪽은 통과했지만, 같은 코드가 3초 미만으로
> 재발동한 사례가 없어 반증만 없는 상태입니다. **바코드를 1.5초 이상 가렸다가 다시 대면
> 쿨다운이 남아 있어도 즉시 잡히는지**를 따로 봐야 합니다.

> **환경 메모** — `adb`는 PATH에 없습니다.
> `C:\Program Files\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`로
> 직접 실행하면 됩니다. 테스트 기기는 `samsung SM-F711N`.

---

## 4. 남은 작업

> **중복 억제 결함 — 해소** — 여기 1순위로 있던 `D1`·`D2`는 고쳐서 [1장](#1-수정한-내용)으로
> 옮겼습니다. 실기기 확인도 2026-08-15에 `c9`(D1)까지 통과했고, D2 재무장만 남았습니다.

### 1순위: 패키지 마감 — `git init`만 남음

2026-08-16에 아래 3건을 처리했습니다.

- **`CHANGELOG.md`, `LICENSE.md` 추가.** 라이선스는 MIT입니다. 동봉한 ZXing.Net은
  Apache-2.0이라 재배포에 문제가 없고, 고지는 `Third Party Notices.md`에 그대로 둡니다.
  MIT가 자기 코드에만 적용된다는 점을 `LICENSE.md` 하단에 적어뒀습니다
- **iOS `NSCameraUsageDescription` 검증기 구현.** `Editor/CameraUsageDescriptionCheck.cs`가
  `IPreprocessBuildWithReport`로 iOS 빌드 직전에 검사하고, 비어 있으면
  `BuildFailedException`으로 빌드를 세웁니다. 패키지에 `Editor/` 어셈블리를 새로 만들었습니다
  (`includePlatforms: ["Editor"]`)
- **자동 시작 토글 추가.** `WebCamSource.startOnEnable`(기본 `true`)

> **`startOnEnable` 기본값을 `true`로 둔 이유** — 패키지로만 보면 `false`가 옳지만, 지금
> `SampleScene`에는 스캔 시작 버튼이 없어서 `false`로 두면 앱이 아무것도 하지 않게 되고 남은
> 실기기 검증(`c5`·`c7`·`D2`)도 막힙니다. 이 항목의 핵심은 하드코딩이던 동작을 인스펙터에
> 드러내는 것이고, 기본값은 한 글자로 뒤집힙니다. 앱에 시작 버튼을 붙이는 시점에 `false`로
> 바꾸는 게 맞습니다.

> **토글은 권한 요청까지 미룹니다** — `startOnEnable`이 꺼져 있으면 `StartSource()`가
> 불릴 때까지 초기화 코루틴 자체를 시작하지 않습니다. 카메라만 안 열고 권한은 미리 물어보면,
> 스캔을 시작하지도 않았는데 다이얼로그가 뜨는 같은 종류의 놀라움이 남기 때문입니다.
> 초기화 전에 `StartSource()`가 불린 경우는 그 호출이 방아쇠가 되고, 준비가 끝나면
> 이어서 카메라를 엽니다.

남은 것:

- **`git init`** — 이 프로젝트는 아직 git 저장소가 아닙니다. git URL로 다른 프로젝트에서
  끌어 쓰려면 필요하고, 패키지가 리포 루트가 아니면 `?path=` 형식을 씁니다

### 2순위: 앱 배선

`AladinBookSearch`는 **`SampleScene`에 아예 붙어 있지 않고**(스크립트 GUID로 씬 전체를
검색해도 안 나옵니다), `BarcodeFilter.On Matched`도 비어 있습니다. ISBN → 알라딘 조회까지
이으려면 컴포넌트를 씬에 올리고 `On Matched`에 연결해야 합니다.

> **폐기된 계획** — 이전 판에서 제안했던 `IBarcodeDecoder` + ZXing 어댑터 분리와
> `versionDefines` 조건부 컴파일은 **접었습니다.** `versionDefines`는 UPM 패키지와 Unity
> 모듈만 조회하는데 ZXing은 NuGetForUnity가 푼 생 DLL이라 애초에 감지되지 않습니다.
> 개인용이라 DLL을 패키지에 동봉하는 쪽이 맞습니다 — 자세한 근거는 [5장](#5-되돌리기-전에-이유를-알아야-하는-것들)에 있습니다.

---

## 5. 되돌리기 전에 이유를 알아야 하는 것들

소스 주석에도 남아 있습니다.

### 패키지 구성

- **ZXing DLL을 패키지에 동봉** — 배포용이라면 어댑터 분리가 맞지만, 혼자 쓸 거면 순수
  오버헤드입니다. `Assets/`의 NuGetForUnity 설치본을 참조하면 패키지가 자기완결적이지 않아
  매 프로젝트에서 "먼저 ZXing 설치"를 기억해야 합니다. 대신 **쓰는 쪽에서 ZXing을 또 설치하면
  어셈블리 중복 에러**가 나므로 둘 중 하나만 둬야 합니다
- **`Assets/Packages/`와 `packages.config` 항목을 함께 삭제** — 폴더만 지우면 NuGetForUnity가
  복원해서 DLL이 두 벌이 됩니다
- **클래스명을 `BarcodeScannerController`로** — 네임스페이스 `Bameoki.BarcodeScanner` 안에
  `BarcodeScanner` 타입이 있으면 이름 해석이 충돌합니다
- **`.androidlib`에 액티비티를 넣지 않음** — 원래 `Assets/Plugins/Android/AndroidManifest.xml`에
  런처 액티비티까지 들어 있었습니다. 그대로 패키지에 넣으면 쓰는 쪽 앱의 진입점을 덮어씁니다.
  권한만 기여하고 액티비티는 앱 쪽에 남깁니다

### 카메라와 프리뷰

- **요청 해상도 상한(1920×1080)** — 해상도를 지정하지 않으면 센서 원본(수천만 화소)이 그대로
  들어와 OS가 앱을 OOM kill 하는 걸 실기기에서 확인함
- **미러링을 `localScale`이 아닌 `uvRect`로 처리** — `localScale` Y 반전은 같은 Transform의
  회전과 합성되어 90/270도에서 대각선 반사가 되고, 회전 방향이 반대로 보임
- **프리뷰 크기를 `AspectRatioFitter`가 아니라 직접 계산** — 회전이 같은 Transform에 걸려
  있는데 그 컴포넌트는 회전을 모른 채 로컬 공간에서만 크기를 잡습니다(E6). RawImage에 붙어
  있으면 자동으로 끕니다
- **크롭 비율은 회전 시 뒤집음** — `scanRegion` 비율은 화면(회전 후) 기준인데 카메라 프레임은
  항상 가로로 들어옴. 중앙 대칭 크롭이라 회전 방향 부호는 몰라도 됨.
  **프리뷰와는 좌표계가 다르다는 점에 주의**
- **카메라를 소유하는 쪽을 패키지에 둠** — 텍스처를 밖에서 받는 구조도 검토했지만, 이 모듈의
  실질 가치가 디코딩이 아니라 권한·수명주기 처리입니다. 중복 억제도 단일 프레임이 아니라
  프레임 스트림의 상태라 스테이트리스 디코더로는 구현할 수 없습니다

### 인식 정확도

- **포맷을 넓게 열지 않음** — 넓힐수록 오인식과 프레임당 비용이 함께 늡니다(E8)
- **접두 검사는 장식이 아님** — EAN-13 체크섬을 통과하는 오인식이 실제로 존재합니다.
  `9791139729771` → `9197139729771`처럼 짝수 자리 두 개가 교환되면 체크섬은 그대로 맞습니다.
  이때 978/979 접두 검사가 마지막 방어선이 됩니다
- **쿨다운 해제 기준은 프레임 수가 아니라 시간** — 단발성 블러로 쿨다운이 풀리면 중복 억제가
  무의미해지므로 완충이 필요합니다. 프레임 수로 세면 `scanInterval`을 만질 때마다 실제 대기
  시간이 따라 움직여, 튜닝 노브 두 개가 서로 얽힙니다(D2)
- **쿨다운은 코드별, 해제는 전체** — 억제는 "이 코드를 방금 발행했다"는 코드 단위 사실이지만,
  미스 구간은 "대상이 프레임에서 사라졌다"는 전역 사실입니다. 그래서 해제는 사전을 통째로
  비웁니다. 이 비대칭이 곧 사전 크기를 묶어두는 장치이기도 합니다(D1)
- **`AspectRatioFitter.aspectMode`를 코드에서 강제 설정했던 이유** — Inspector 기본값 `None`이면
  `aspectRatio`를 넣어도 박스 크기가 조정되지 않는 함정. 지금은 컴포넌트 자체를 쓰지 않지만,
  다시 도입한다면 같은 함정을 밟게 됩니다

---

패키지 사용법은 `Packages/com.bameoki.barcodescanner/README.md`에 따로 있습니다.
이 문서는 왜 그렇게 되어 있는지를 다룹니다.

같은 내용이 아티팩트로도 올라가 있고 그 원본은 `Docs/BarcodeScanner.artifact.html`입니다 —
셋은 같은 판이므로 한쪽만 고치지 말 것.
