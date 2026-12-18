[한국어](../docs/01-tool-overview-and-architecture.md) · [English](../docs-en/01-tool-overview-and-architecture.md) · [日本語](../docs-ja/01-tool-overview-and-architecture.md) · [简体中文](../docs-zh-CN/01-tool-overview-and-architecture.md)

# 01. 도구 개요 및 아키텍처 (Tool Overview & Architecture)

## 1. 개요
**BCL Porting & Mod Crash Assistant**는 Unity 게임의 모딩 시 흔히 발생하는 BCL 스트리핑으로 인한 모드로더 부트스트랩 실패 및 런타임 크래시를 오프라인에서 안전하게 진단하고 치유하기 위한 전문 도구입니다.

- **핵심 철학**: 
  - 게임 바이너리를 직접 실행하지 않고 **순수 정적 분석(`Mono.Cecil`)**만으로 위험 요소를 감지합니다.
  - 파일 조작 시 항상 **SHA-256 해시 기반 무결성 검증**과 **자동 백업/자동 롤백**을 기본 원칙으로 합니다.

---

## 2. 기술 스택 및 라이브러리

| 구성 요소 | 기술 스택 | 설명 |
|---|---|---|
| **런타임 프레임워크** | **.NET 8 (LTS)** | 고성능 파일 I/O 및 최신 C# 언어 기능 활용 |
| **UI 프레임워크** | **Avalonia UI 12** | 크로스플랫폼 XAML 데스크톱 UI, 반응형 렌더링 |
| **MVVM 패턴** | **CommunityToolkit.Mvvm** | `[ObservableProperty]`, `[RelayCommand]` 기반 클린 아키텍처 |
| **정적 분석 엔진** | **Mono.Cecil 0.11.6** | 게임 실행 없이 PE 어셈블리 메타데이터, 타입, 메서드 시그니처 분석 |
| **테스트 프레임워크** | **xUnit + Avalonia.Headless** | 비헤드리스 단위 테스트 및 UI 헤드리스 세션 테스트 지원 |

---

## 3. 솔루션 및 프로젝트 구조

```text
bcl tool app/
├── Assets/                          # UI 리소스 (아이콘 등)
├── Models/                          # 데이터 모델 계층
│   ├── AssemblyDiffItem.cs          # 어셈블리 비교 결과 항목
│   ├── BclStrippingResult.cs        # 스트리핑 검사 결과 및 열거형 상태
│   ├── CrashDiagnosisResult.cs      # 로그 진단 결과 및 크래시 분류
│   ├── DonorCandidate.cs            # 도너 후보 순위 및 BCL 프로파일(Unity·mscorlib)
│   └── InstalledGame.cs             # 탐색된 게임 인스턴스 정보
├── Services/                        # 비즈니스 로직 및 코어 엔진
│   ├── BclAssemblyCatalog.cs           # BCL / 게임·엔진 코드 / NuGet 패키지 이름 분류
│   ├── BclAssemblyInspectorService.cs  # 양쪽 디렉터리 어셈블리 비교 및 이식 권장 판정
│   ├── BclStrippingDetectorService.cs  # 17개 표본 API 기반 BCL 스트리핑 정적 검출
│   ├── BclTransplantService.cs         # 백업 생성, SHA-256 검증 이식 및 롤백/복원
│   ├── CrashLogAnalyzerService.cs      # MelonLoader/Player.log 정규식 진단 엔진
│   ├── DonorSearchService.cs           # Unity LTS 줄·mscorlib 온전성 기반 도너 자동 탐색
│   └── GameDiscoveryService.cs         # Steam 라이브러리 및 Unity 게임 자동 탐색
├── ViewModels/                      # MVVM 뷰모델 계층
│   ├── AssemblyDiffViewModel.cs     # 어셈블리 비교 탭 VM
│   ├── GameDiscoveryViewModel.cs    # 스트리핑 게임 자동 감지 탭 VM
│   ├── LogAnalyzerViewModel.cs      # 크래시 로그 진단 탭 VM
│   ├── MainWindowViewModel.cs       # 탭 네비게이션 및 전체 관리자 VM
│   ├── TransplantViewModel.cs       # 안전 이식 및 복원 탭 VM
│   └── ViewModelBase.cs             # 기본 VM 베이스
├── Views/                           # Avalonia XAML 뷰 계층
│   ├── MainWindow.axaml             # 메인 윈도우 UI 정의 (4대 탭 구성)
│   └── MainWindow.axaml.cs          # 메인 윈도우 코드 비하인드
├── BclToolApp.Tests/                # 단위 테스트 프로젝트 (xUnit)
│   ├── BclStrippingDetectorTests.cs # 스트리핑 감지 엔진 검증
│   ├── BugReproTests.cs             # 실환경 재현 버그 회귀 테스트
│   ├── DiagnosticRegressionTests.cs # 로그 진단기 회귀 테스트
│   ├── DonorSearchTests.cs          # 도너 자동 탐색 순위·제외 규칙 테스트
│   ├── GameDiscoveryTests.cs        # 스팀 라이브러리 탐색 테스트
│   ├── PortingTests.cs              # 이식/백업/복원·롤백 테스트
│   └── UnitTest1.cs                 # 로그 진단기 기본 분류 테스트
└── docs/                            # 기술 문서
```

---

## 4. 4대 핵심 모듈 상호작용

```mermaid
sequenceDiagram
    autonumber
    actor User as 사용자 (화영왕)
    participant GD as GameDiscovery (감지)
    participant Det as StrippingDetector (검사)
    participant Log as LogAnalyzer (로그진단)
    participant Diff as AssemblyDiff (비교)
    participant Trans as Transplant (이식)

    User->>GD: 스팀 라이브러리 스캔 요청
    GD->>Det: 발견된 게임의 Managed BCL 정적 검사 (17개 표본 API)
    Det-->>GD: 스트리핑 의심 (Suspected) / 통과 판정
    GD-->>User: 의심 게임 목록 우선 표시

    opt 크래시 로그가 있는 경우
        User->>Log: MelonLoader/Latest.log 입력
        Log-->>User: BCL API 누락 진단 및 타깃 어셈블리 제시
    end

    User->>Diff: 대상 게임 지정 (도너는 자동 탐색 후 순위 제시, 직접 입력도 가능)
    Diff-->>User: 누락 DLL 목록 (MissingInGame) 및 버전 비교 표시
    
    User->>Trans: 안전 이식 실행 (ExecuteTransplant)
    Trans->>Trans: 1) 원본 Managed 폴더 SHA-256 백업 (.bcl-backup.json)
    Trans->>Trans: 2) Donor DLL 메모리 검증 후 복사
    Trans->>Trans: 3) 바이트 무결성 대조 (실패 시 즉시 자동 롤백)
    Trans-->>User: 이식 완료 및 로그 출력
```
