[한국어](../docs/01-tool-overview-and-architecture.md) · [English](../docs-en/01-tool-overview-and-architecture.md) · [日本語](../docs-ja/01-tool-overview-and-architecture.md) · [简体中文](../docs-zh-CN/01-tool-overview-and-architecture.md)

> This is a translation of the Korean document.

# 01. Tool Overview & Architecture

## 1. Overview
**BCL Porting & Mod Crash Assistant** is a specialized tool for safely diagnosing and curing mod-loader bootstrap failures and runtime crashes offline caused by BCL stripping during Unity game modding.

- **Core Philosophy**:
  - Detects risk factors purely via **static analysis (`Mono.Cecil`)** without executing game binaries directly.
  - Always enforces **SHA-256 hash-based integrity verification** and **automatic backup / automatic rollback** for any file modification.

---

## 2. Tech Stack & Libraries

| Component | Tech Stack | Description |
|---|---|---|
| **Runtime Framework** | **.NET 8 (LTS)** | High-performance file I/O and modern C# language features |
| **UI Framework** | **Avalonia UI 12** | Cross-platform XAML desktop UI with responsive rendering |
| **MVVM Pattern** | **CommunityToolkit.Mvvm** | Clean architecture built on `[ObservableProperty]` and `[RelayCommand]` |
| **Static Analysis Engine** | **Mono.Cecil 0.11.6** | Analyzes PE assembly metadata, types, and method signatures without running the game |
| **Testing Framework** | **xUnit + Avalonia.Headless** | Supports non-UI unit tests and headless UI session tests |

---

## 3. Solution & Project Structure

```text
bcl tool app/
├── Assets/                          # UI resources (icons, etc.)
├── Models/                          # Data model layer
│   ├── AssemblyDiffItem.cs          # Assembly comparison result item
│   ├── BclStrippingResult.cs        # Stripping scan result & status enum
│   ├── CrashDiagnosisResult.cs      # Log diagnosis result & crash category
│   ├── DonorCandidate.cs            # Donor candidate ranking & BCL profile (Unity/mscorlib)
│   └── InstalledGame.cs             # Discovered game instance info
├── Services/                        # Business logic & core engines
│   ├── BclAssemblyCatalog.cs           # Classifies BCL / game & engine code / NuGet packages
│   ├── BclAssemblyInspectorService.cs  # Compares two directories and determines transplant recommendations
│   ├── BclStrippingDetectorService.cs  # Static BCL stripping detector based on 17 sample APIs
│   ├── BclTransplantService.cs         # Backup creation, SHA-256 verified transplant, and rollback/restore
│   ├── CrashLogAnalyzerService.cs      # Regex diagnosis engine for MelonLoader/Player.log
│   ├── DonorSearchService.cs           # Auto donor search based on Unity LTS line & mscorlib completeness
│   └── GameDiscoveryService.cs         # Auto-discovers Steam libraries and Unity games
├── ViewModels/                      # MVVM view-model layer
│   ├── AssemblyDiffViewModel.cs     # Assembly comparison tab VM
│   ├── GameDiscoveryViewModel.cs    # Stripped game auto-detection tab VM
│   ├── LogAnalyzerViewModel.cs      # Crash log diagnosis tab VM
│   ├── MainWindowViewModel.cs       # Tab navigation & overall manager VM
│   ├── TransplantViewModel.cs       # Safe transplant & restore tab VM
│   └── ViewModelBase.cs             # Base VM class
├── Views/                           # Avalonia XAML view layer
│   ├── MainWindow.axaml             # Main window UI definition (4 main tabs)
│   └── MainWindow.axaml.cs          # Main window code-behind
├── BclToolApp.Tests/                # Unit test project (xUnit)
│   ├── BclStrippingDetectorTests.cs # Stripping detector engine verification
│   ├── BugReproTests.cs             # Real-world bug reproduction regression tests
│   ├── DiagnosticRegressionTests.cs # Log analyzer regression tests
│   ├── DonorSearchTests.cs          # Auto donor search ranking & exclusion tests
│   ├── GameDiscoveryTests.cs        # Steam library discovery tests
│   ├── PortingTests.cs              # Transplant/backup/restore/rollback tests
│   └── UnitTest1.cs                 # Basic log analyzer classification tests
└── docs/                            # Technical documentation
```

---

## 4. Interaction Across the 4 Core Modules

```mermaid
sequenceDiagram
    autonumber
    actor User as User (Hwayoungwang)
    participant GD as GameDiscovery (Detect)
    participant Det as StrippingDetector (Scan)
    participant Log as LogAnalyzer (Diagnose)
    participant Diff as AssemblyDiff (Compare)
    participant Trans as Transplant (Port)

    User->>GD: Request Steam library scan
    GD->>Det: Static check of Managed BCL for found games (17 sample APIs)
    Det-->>GD: Verdict: Suspected / Passed
    GD-->>User: Display suspected games first

    opt When a crash log exists
        User->>Log: Input MelonLoader/Latest.log
        Log-->>User: Diagnose missing BCL API & suggest target assemblies
    end

    User->>Diff: Specify target game (auto-searches & ranks donors; manual input also supported)
    Diff-->>User: Show missing DLL list (MissingInGame) & version comparison
    
    User->>Trans: Execute Safe Transplant (ExecuteTransplant)
    Trans->>Trans: 1) SHA-256 backup of original Managed folder (.bcl-backup.json)
    Trans->>Trans: 2) Load Donor DLLs into memory, verify & copy
    Trans->>Trans: 3) Byte-level integrity check (instant auto-rollback on failure)
    Trans-->>User: Transplant complete & log output
```
