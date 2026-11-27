# bcl tool app — 인수인계 문서 (AGENTS.md)

> 작성일 2026-11-15 · 최종 갱신 2026-11-27 (v1.3.0 릴리즈). 폴더의 코드·프로젝트 파일·기존 문서와 실제 게임 설치 폴더(Steam `.acf`, `UnityPlayer.dll`, `MelonLoader.dll`)를 읽어 정리했다.
> 이 문서 작성 시점에 인게임 재검증은 하지 않았다. **"실측"** 표시는 디스크에서 직접 읽은 값, **"미확인"**은 다음 세션에서 확인할 항목이다.

## 0. 프로젝트 개요

- **무엇인가:** BCL 이식 & 모드 크래시 도우미(Avalonia, net8, v1.3.0). 스트리핑된 Mono BCL을 탐지하고, 도너 게임에서 BCL을 찾아 이식하며, MelonLoader 크래시 로그를 분석. 테스트 `BclToolApp.Tests` (114개 통과, 경고 0개), 문서 `docs/01~`, `STRIPPING_RESULTS.md`.
- **종류:** 게임 모드가 아닌 앱/도구
- **최근 수정일(파일 기준):** 2026-11-27
- **git 원격:** `origin` (`https://github.com/magjangin/bcl-tool-app.git`), `local` (`H:\local-repos\bcl tool app.git`)
- **최근 커밋:**
  - `4428f3c Add GitHub Sponsors funding configuration`
  - `84d5bbc feat: find the donor BCL automatically and preselect what to transplant`
  - `6192327 docs: align docs with code and record verified donor findings`
  - `c76aece fix: detect the BCL gaps that actually crash mod loaders`
  - `71fafba feat: customize app icon with modern BCL tool design`
- **먼저 읽을 기존 문서:**
  - [README.md](README.md)
  - [REVIEW.md](REVIEW.md)
  - [STRIPPING_RESULTS.md](STRIPPING_RESULTS.md)
  - [docs\01-tool-overview-and-architecture.md](docs/01-tool-overview-and-architecture.md)
  - [docs\02-melonloader-bcl-stripping-guide.md](docs/02-melonloader-bcl-stripping-guide.md)
  - [docs\03-crash-diagnosis-and-patterns.md](docs/03-crash-diagnosis-and-patterns.md)
  - [docs\04-safety-backup-and-integrity.md](docs/04-safety-backup-and-integrity.md)
  - [docs\05-known-issues-and-improvements.md](docs/05-known-issues-and-improvements.md)
  - [docs\README.md](docs/README.md)

## 1. 게임 버전 및 고정 여부

- 게임 모드가 아니므로 해당 없음.

## 2. 런타임 백엔드 및 디컴파일 경로

- 게임 모드가 아님. 런타임/언어: .NET (`net8.0`)
- 모드/앱 프로젝트 `BclToolApp.csproj` 타깃 프레임워크: `net8.0` (SDK 스타일)
- 모드/앱 프로젝트 `BclToolApp.Tests\BclToolApp.Tests.csproj` 타깃 프레임워크: `net8.0` (SDK 스타일)

## 3. 설계 의도와 우회 사유 (Rationale)

코드 주석과 기존 문서에서 작성자가 남긴 의도·주의 문장을 그대로 옮겼다(파일:줄).

- `README.md:23` — 🛠️ 핵심 기능 (4대 모듈)
- `REVIEW.md:34` — 런타임/프로파일 사전 검사 (높음)**: 지금은 관리형 DLL인지 검증할 뿐, Mono/IL2CPP, Unity 버전, AssemblyName/PublicKeyToken, 참조 의존성, API 시그니처 및 실행 아키텍처의 호환성을 보장하지 않는다. 이식 계획 화면에서 대상/기증 런타임, 변경 목록, 의존성 결손과 핵심 DLL 위험을 먼저 보여주는 기능이 필요하다. 특히 mscorlib는 별도
- `STRIPPING_RESULTS.md:14` — mscorlib 2.x 게임 111개는 모두 `GetPEKind`가 있어, 새 표본 때문에 생긴 오탐은 없다.
- `STRIPPING_RESULTS.md:54` — Neon Abyss와 Zombie Rollerz의 **현재 DLL은 17개 표본 API를 모두 통과**한다. 이미 이식된 상태이기 때문이다.
- `docs\02-melonloader-bcl-stripping-guide.md:56` — Donor BCL 선택 요령 및 주의사항
- `docs\02-melonloader-bcl-stripping-guide.md:73` — PE 파일은 정렬 단위로 크기가 맞춰져 다른 버전도 크기가 같을 수 있습니다. 이식이 성공한 이유는 같은 LTS 줄 안에서 Mono 런타임과 BCL 사이의 인터페이스가 유지되었기 때문으로 보입니다. 반대로 엔진 해시까지 같은 게임만 찾으면 Zombie Rollerz는 도너가 0개가 됩니다.
- `docs\02-melonloader-bcl-stripping-guide.md:78` — 그래서 자동 탐색은 **온전성을 패치 거리보다 먼저** 봅니다: 같은 줄 후보 중 메서드 수가 최대치의 99%에 못 미치면 순위를 내리고 이유를 표시합니다. 2026-09-30 실측(설치된 Mono 게임 671개)에서 Neon Abyss(2018.4.21)의 1순위는 같은 버전의 Mask of Mists가 아니라 Deep Sky Derelicts(2018.4.20, 26,114개)였고 Mas
- `docs\02-melonloader-bcl-stripping-guide.md:84` — [권장 BCL 자동 선택]이 이 비교를 대신합니다: **BCL 이름이면서 도너 쪽 파일이 더 큰 것**만 체크합니다. 실측(Saga of Yurina, Unity 6000.3.14f1 → 도너 Cozy Marbles)에서 `mscorlib`(2,729,472→4,632,064), `System`, `System.Core`, `System.Xml`, `System.Configuration`, 
- `Services\DonorSearchService.cs:22` — The whole window is inspected even after enough candidates pass, because the method counts of the

## 4. 핵심 훅 시그니처와 주입 파이프라인

- **주요 소스 파일(큰 순):**
  - `Services\CrashLogAnalyzerService.cs`
  - `Services\DonorSearchService.cs`
  - `BclToolApp.Tests\BugReproTests.cs`
  - `BclToolApp.Tests\DonorSearchTests.cs`
  - `Services\BclTransplantService.cs`
  - `Services\GameDiscoveryService.cs`
  - `BclToolApp.Tests\BclStrippingDetectorTests.cs`
  - `ViewModels\AssemblyDiffViewModel.cs`
  - `BclToolApp.Tests\PortingTests.cs`
  - `Services\BclAssemblyInspectorService.cs`
  - `Services\BclStrippingDetectorService.cs`
  - `ViewModels\GameDiscoveryViewModel.cs`

## 5. 시도했다가 실패한 것들 (Dead Ends)

코드 주석과 기존 문서에서 실패·크래시·금지 관련 문장을 그대로 옮겼다(파일:줄). 같은 방법을 다시 시도하기 전에 해당 위치를 읽을 것.

- `README.md:5` — BCL Porting & Mod Crash Assistant (BCL Tool App)
- `README.md:11` — Unity 게임 모딩(MelonLoader, BepInEx 등) 시 Unity의 **관리 코드 스트리핑(Managed Code Stripping)**으로 인해 발생하는 BCL(Base Class Library: `mscorlib.dll`, `System.Core.dll` 등) 결손 및 모드로더 부트스트랩 실패/크래시를 오프라인에서 안전하게 탐지, 진단, 복구(이식)하는 크로스플랫폼 GUI 데
- `README.md:18` — SHA-256 무결성 및 자동 롤백**: 파일 이식 시 원본 파일 해시 기반 백업(`.bcl-backup.json`)을 자동 생성하며, 복사 중 오류나 검증 실패가 나면 바꾼 파일을 되돌립니다. 앱이 실행 중인 동안의 오류에 한하며, 강제 종료나 전원 차단까지 보장하는 트랜잭션은 아닙니다.
- `README.md:25` — 🔍 스트리핑 게임 자동 감지 (`Game Discovery & Stripping Detector`)
- `README.md:27` — `mscorlib.dll`과 `System.Core.dll`의 **17개 표본 API** 존재 여부를 Cecil로 정적 검사하여 스트리핑 의심 게임을 선별합니다. 모드로더가 실제로 실패하는 `Module.GetPEKind`·`TypeInfo` 가상 메서드와 일반 BCL API(Activator, Reflection, DynamicMethod, ILGenerator, LINQ, Expressi
- `README.md:30` — 🩺 크래시 로그 진단기 (`Crash Log Analyzer`)
- `README.md:32` — BCL 결손(`MissingMethodException`, `TypeLoadException`, MelonLoader의 `VTable setup of type ... failed`, `FileNotFoundException`), 엔진 내부 icall, 모드로더 부트스트랩 실패, 런타임 프로파일(.NET 2.0 vs .NET 4.6+) 불일치를 자동 분류하고 맞춤형 해결 가이드를 제공합니다.
- `README.md:44` — 이식 과정 중 오류 발생 시 즉시 이전 상태로 자동 롤백하며, 원클릭으로 원본 복원이 가능합니다.
- `Program.cs:8` — Initialization code. Don't use any Avalonia, third-party APIs or any
- `Program.cs:15` — Avalonia configuration, don't remove; also used by visual designer.
- `BclToolApp.Tests\BclStrippingDetectorTests.cs:81` — Shape of Neon Abyss's original mscorlib: every common API kept, GetPEKind and most of TypeInfo stripped.
- `BclToolApp.Tests\BclStrippingDetectorTests.cs:93` — mscorlib 2.0 never had TypeInfo (.NET 4.5); that is the profile, not stripping.
- `BclToolApp.Tests\BugReproTests.cs:22` — Each test asserts the correct behaviour, so a failure reproduces a known bug.
- `BclToolApp.Tests\BugReproTests.cs:51` — ---------- Crash log analyzer ----------
- `BclToolApp.Tests\BugReproTests.cs:77` — Real MelonLoader failure on a stripped mscorlib.
- `BclToolApp.Tests\BugReproTests.cs:93` — Shape of the In Falsus Demo case: a stripped third-party ZString.dll, not the BCL.
- `BclToolApp.Tests\DonorSearchTests.cs:275` — Stripped BCL in the game, intact in the donor, plus files that must never be transplanted.
- `Services\BclAssemblyInspectorService.cs:106` — A stripped BCL is smaller than the intact one; that is the signal the transplant reverses.

## 6. 빌드 명령 및 배포 경로

- 솔루션: `BclToolApp.sln`
- `BclToolApp.csproj`:
  ```powershell
  dotnet build "BclToolApp.csproj" -c Release
  ```
- `BclToolApp.Tests\BclToolApp.Tests.csproj`:
  ```powershell
  dotnet build "BclToolApp.Tests\BclToolApp.Tests.csproj" -c Release
  ```

## 7. 다음 작업자에게

- 작업 전 기존 문서(0절)부터 읽는다.
- 인게임 동작을 확인하면 3·5절의 **미확인** 항목을 실제 내용으로 바꾼다.

## 8. 2026-11-23 감사 요약

- 전 파일 감사 결과 구조는 양호(Services/ViewModels 분리, 테스트 105개). 병목 2곳 병렬화: `GameDiscoveryService.Discover`, `DonorSearchService.Find` (상세는 docs/05 "성능 개선 기록").
- 리팩토링 후보(미실시, 회귀 테스트 보강 후): `CrashLogAnalyzerService`의 `IsGameSpecificMember` 휴리스틱과 `ClassifyCrash` 분기 분할.
- 인게임·GUI 실기 검증은 하지 않음(단위 테스트만 통과).

## 9. 2026-11-26 v1.1.0 릴리즈 및 안정성 강화 요약

- **업데이트 내성 및 파일 무결성 강화:**
  - `BclTransplantService`: 스팀 무결성 검사나 업데이트 후 파일에 걸릴 수 있는 `ReadOnly` 속성을 자동 감지 및 해제(`EnsureWritable`, `SafeDelete`). 롤백 및 백업 복원 시 쓰기/삭제 권한 오류 차단.
  - `BclAssemblyCatalog`: 최신 .NET 어셈블리(`System.Threading.Channels.dll`, `System.Formats.Asn1.dll` 등)를 NuGet 제외 목록에 추가하여 최신 런타임/서드파티 BCL 오인식 방지.
- **병목 및 UI 반응성 개선:**
  - `AssemblyDiffViewModel.Scan`: 비동기 래퍼 `ScanAsync()` 및 `IsScanning` 상태 바인딩 제공.
  - `TransplantViewModel`: `ExecuteTransplantAsync()`, `RestoreLastBackupAsync()` 및 `IsTransplanting` 상태 바인딩 제공. 기존 동기 명령과 100% 호환성 유지.
- **빌드 및 품질:**
  - 버전 메타데이터 명시: v1.1.0 (`BclToolApp.csproj`).
  - 신규 회귀 테스트 추가: `ReadOnlyFileTransplantAndRestoreCanSucceed`, `AsyncViewModelScanningAndTransplantWork` (총 107개 테스트 통과, 경고 0개).

## 10. 2026-11-27 v1.2.0 심층 개선 요약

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

## 11. 2026-11-27 v1.3.0 심층 추론 및 전문가 기능 강화 요약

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
