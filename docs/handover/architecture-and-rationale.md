# bcl tool app — 아키텍처, 설계 의도 및 메타데이터

> 작성일 2026-11-15 · 최종 갱신 2026-11-27 (v1.3.0 릴리즈). 폴더의 코드·프로젝트 파일·기존 문서와 실제 게임 설치 폴더(Steam `.acf`, `UnityPlayer.dll`, `MelonLoader.dll`)를 읽어 정리했다.
> 이 문서 작성 시점에 인게임 재검증은 하지 않았다. **"실측"** 표시는 디스크에서 직접 읽은 값, **"미확인"**은 다음 세션에서 확인할 항목이다.

## 1. 프로젝트 메타데이터 및 저장소 정보

- **무엇인가:** BCL 이식 & 모드 크래시 도우미(Avalonia, net8, v1.3.0). 스트리핑된 Mono BCL을 탐지하고, 도너 게임에서 BCL을 찾아 이식하며, MelonLoader 크래시 로그를 분석. 테스트 `BclToolApp.Tests` (114개 통과, 경고 0개), 문서 `docs/01~`, `STRIPPING_RESULTS.md`.
- **종류:** 게임 모드가 아닌 앱/도구 (게임 버전 고정 및 게임 런타임 백엔드 해당 없음)
- **최근 수정일(파일 기준):** 2026-11-27
- **런타임/언어:** .NET (`net8.0`)
  - `BclToolApp.csproj` 타깃 프레임워크: `net8.0` (SDK 스타일)
  - `BclToolApp.Tests\BclToolApp.Tests.csproj` 타깃 프레임워크: `net8.0` (SDK 스타일)
  - 솔루션: `BclToolApp.sln`
- **git 원격:**
  - `origin`: `https://github.com/magjangin/bcl-tool-app.git`
  - `local`: `H:\local-repos\bcl tool app.git`
- **최근 커밋 (기준 시점 2026-11-27):**
  - `4428f3c Add GitHub Sponsors funding configuration`
  - `84d5bbc feat: find the donor BCL automatically and preselect what to transplant`
  - `6192327 docs: align docs with code and record verified donor findings`
  - `c76aece fix: detect the BCL gaps that actually crash mod loaders`
  - `71fafba feat: customize app icon with modern BCL tool design`

## 2. 주요 소스 파일 (큰 순)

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

## 4. 다음 작업자 안내

- 작업 전 기존 문서(`README.md`, `REVIEW.md`, `STRIPPING_RESULTS.md`, `docs/README.md`, `docs/01`~`05`)부터 읽는다.
- 인게임 동작 및 GUI 실기 검증을 완료하면 본 문서(설계 의도) 및 `docs/handover/dead-ends-and-gotchas.md`의 **미확인** 항목을 실제 확인 내용으로 갱신한다.
