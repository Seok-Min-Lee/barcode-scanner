# Changelog

이 파일의 형식은 [Keep a Changelog](https://keepachangelog.com/ko/1.1.0/)를 따르고,
버전은 [유의적 버전](https://semver.org/lang/ko/)을 따릅니다.

## [Unreleased]

### 추가

- `WebCamSource.startOnEnable` (기본값 `true`) — 컴포넌트가 활성화될 때 자동으로 스캔을
  시작할지 정합니다. 끄면 `StartSource()`를 부를 때까지 카메라를 열지 않고 **권한 요청도
  하지 않습니다.** 스캔을 시작하지도 않았는데 권한 다이얼로그가 뜨는 걸 막기 위한 것으로,
  시작 버튼을 두는 앱이라면 꺼야 합니다. 기존에는 토글 없이 항상 시작했습니다.
- iOS `NSCameraUsageDescription` 빌드 전 검증기 — 비어 있으면 빌드를 실패시킵니다.
  비어 있는 채로 빌드하면 iOS가 카메라 접근 시점에 앱을 종료시키는데, 실기기에서야
  발견하면 원인 추적에 시간이 많이 듭니다.
- `LICENSE.md` (MIT), `CHANGELOG.md`.

## [0.1.0] - 2026-08-14

단일 파일 `BarcodeScanner.cs`를 UPM 패키지로 분리한 최초 버전. 아직 배포한 적은 없습니다.

### 추가

- `WebCamSource` — 카메라 권한, 디바이스 선택, `WebCamTexture` 수명주기.
- `BarcodeScannerController` — 스캔 루프, 크롭, ZXing 디코딩, 중복 억제.
- `WebCamPreview` — RawImage 회전·미러 동기화와 rect 크기 계산.
- `BarcodeFilter` — 포맷·접두·접미·길이·숫자 규칙. 하드코딩이던 ISBN 판별을 대체합니다.
- `BarcodeScannerStatusText` — 상태·결과를 TMP와 콘솔로. 한국어 문구는 전부 여기 모였습니다.
- `Runtime/Plugins/Android/BarcodeScanner.androidlib` — 카메라 권한을 라이브러리 매니페스트로
  기여합니다. 액티비티는 넣지 않습니다(쓰는 쪽 앱의 진입점을 덮어쓰기 때문).

### 수정

- 권한 거부 시 무한 대기 — 폴링을 `PermissionCallbacks`로 교체했습니다.
- 권한 승인 직후 카메라 목록이 비어 있는 문제 — `deviceDiscoveryTimeout`(기본 3초) 동안 대기.
- 스캔당 수 MB 할당 — 버퍼 재사용과 크롭 중간 버퍼 제거로 정상 상태 **스캔당 0바이트**.
- 앱 백그라운드 복귀 시 프리뷰 정지 — 일시정지에 카메라를 닫고 복귀에 새로 엽니다.
- `OnDisable` 미처리로 카메라가 계속 돌던 문제.
- 회전 시 프리뷰 종횡비가 어긋나던 문제 — `AspectRatioFitter` 대신 rect를 직접 계산합니다.
- `.androidlib`에 `namespace`가 없어 AGP 8에서 Gradle이 실패하던 문제 — `build.gradle`을
  패키지에 직접 넣었습니다.
- UPC_E 오인식이 중복 억제를 무력화하던 문제 — 포맷을 인스펙터 설정으로 빼고 기본값을
  `Ean13` 하나로 좁혔습니다.
- 중복 억제가 코드 하나만 기억해, 바코드가 둘 이상 붙은 대상에서 서로의 쿨다운을 무효화하던
  문제 — 코드별 사전으로 교체했습니다.
- 쿨다운 해제 기준을 프레임 수에서 시간으로 — `missFramesToRearm`(int 2) →
  `missSecondsToRearm`(float 1.5). 단위가 바뀌므로 `FormerlySerializedAs`는 쓰지 않았습니다.
