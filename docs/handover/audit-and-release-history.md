# bcl tool app — 감사 및 릴리즈 이력 (v1.1.0 ~ v1.3.0)

## 1. 2026-11-23 감사 요약

- 전 파일 감사 결과 구조는 양호(Services/ViewModels 분리, 테스트 105개).
- 병목 2곳 병렬화: `GameDiscoveryService.Discover`, `DonorSearchService.Find` (상세는 `docs/05-known-issues-and-improvements.md` "성능 개선 기록").
- 리팩토링 후보(미실시, 회귀 테스트 보강 후): `CrashLogAnalyzerService`의 `IsGameSpecificMember` 휴리스틱과 `ClassifyCrash` 분기 분할.
- 인게임·GUI 실기 검증은 하지 않음(단위 테스트만 통과).

## 2. 2026-11-26 v1.1.0 릴리즈 및 안정성 강화 요약

- **업데이트 내성 및 파일 무결성 강화:**
  - `BclTransplantService`: 스팀 무결성 검사나 업데이트 후 파일에 걸릴 수 있는 `ReadOnly` 속성을 자동 감지 및 해제(`EnsureWritable`, `SafeDelete`). 롤백 및 백업 복원 시 쓰기/삭제 권한 오류 차단.
  - `BclAssemblyCatalog`: 최신 .NET 어셈블리(`System.Threading.Channels.dll`, `System.Formats.Asn1.dll` 등)를 NuGet 제외 목록에 추가하여 최신 런타임/서드파티 BCL 오인식 방지.
- **병목 및 UI 반응성 개선:**
  - `AssemblyDiffViewModel.Scan`: 비동기 래퍼 `ScanAsync()` 및 `IsScanning` 상태 바인딩 제공.
  - `TransplantViewModel`: `ExecuteTransplantAsync()`, `RestoreLastBackupAsync()` 및 `IsTransplanting` 상태 바인딩 제공. 기존 동기 명령과 100% 호환성 유지.
- **빌드 및 품질:**
  - 버전 메타데이터 명시: v1.1.0 (`BclToolApp.csproj`).
  - 신규 회귀 테스트 추가: `ReadOnlyFileTransplantAndRestoreCanSucceed`, `AsyncViewModelScanningAndTransplantWork` (총 107개 테스트 통과, 경고 0개).

## 3. 2026-11-27 v1.2.0 심층 개선 요약

- **다중 백업 히스토리 관리자 (`FindBackups` & `RestoreSelectedBackup`):**
  - 기존 앱 메모리 기반 단일 백업 한계를 넘어 상위 디렉터리의 `.bcl-backup.json` 메타데이터를 스캔하여 백업 시점/파일 수 목록을 시각화하고 원하는 시점으로 선택 복원 지원.
- **수동 이식 원본(`.orig`) 감지 지원:**
  - 사용자가 기존에 남긴 `mscorlib.dll.orig` 등을 자동 감지하여 이력 안내 및 UI에 백업 뱃지 표시.
- **크래시 로그 진단 확장:**
  - Mono 런타임 인스턴스 필드 레이아웃 실패(`TypeLoadException: Invalid type ... for instance field ...`) 패턴 추가 분류 지원.
- **핵심 누락 BCL 선택 지원:**
  - 게임에 전혀 없는 핵심 BCL(`System.Core.dll` 등)도 원클릭으로 안전하게 자동 선택할 수 있는 `IncludeMissingCriticalBcl` 옵션 제공.
- **도너 사전 검증 강화:**
  - `UseAsDonor` 시 mscorlib 누락 및 스트리핑 의심 게임에 대한 실시간 경고 피드백 제공.
- **테스트 및 품질:**
  - 4건의 신규 단위/통합 테스트 추가로 총 111개 테스트 전체 통과 (경고 0개).

## 4. 2026-11-27 v1.3.0 심층 추론 및 전문가 기능 강화 요약

- **양방향 심볼 대조 검사 (Side-by-Side Symbol Comparison):**
  - 게임과 도너 어셈블리를 동시에 검사하여 `게임: ❌ 미발견 | 도너: ✅ 발견됨 (이식 시 해결 가능)` 형태로 결정적 스트리핑 결손 진단 피드백 제공.
- **심볼 검사 대상 멤버 확장:**
  - 타입/메서드뿐만 아니라 프로퍼티(`Properties`), 필드(`Fields`), 이벤트(`Events`)까지 전수 대조 지원. `::` 구분자 및 네스티드 타입 정규화.
- **이너 익셉션 연쇄 파싱 (`--->`):**
  - `TypeInitializationException` / `TargetInvocationException` 등의 래퍼 예외 한 줄 내에 포함된 실제 BCL 원인 예외(`MissingMethodException` 등)를 직접 추출하여 정밀 진단.
- **도너 비-런타임 에디터 프로파일 필터링:**
  - Unity Editor 내 `gac`, `xbuild`, `monodoc` 등 불완전한 도구 폴더를 도너 후보에서 사전 차단.
- **테스트 및 릴리즈:**
  - 총 114개 테스트 전체 통과 (경고 0개), `bin/Publish/v1.3.0/` 산출물 생성.
