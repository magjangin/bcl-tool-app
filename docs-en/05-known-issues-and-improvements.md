[한국어](../docs/05-known-issues-and-improvements.md) · [English](../docs-en/05-known-issues-and-improvements.md) · [日本語](../docs-ja/05-known-issues-and-improvements.md) · [简体中文](../docs-zh-CN/05-known-issues-and-improvements.md)

> This is a translation of the Korean document.

# 05. Known Issues & Roadmap

## 1. Resolved Reproduction Tests (19 Cases)

`BclToolApp.Tests/BugReproTests.cs` contains edge cases and regression tests gathered from real Steam libraries and modding environments, all resolved and passing. Total tests stand at 114, all passing (2026-11-27 v1.3.0: added 3 cases including inner-exception chain parsing, bidirectional symbol comparison, and property/field symbol inspection, achieving 0 build warnings).

| # | Test Name | Original Symptom | Resolution |
|:---:|---|---|---|
| **1** | `MonoTypeLoadTokenFormatForStrippedBclTypeIsTransplantCandidate` | Missed parsing Mono-specific token format (`with token 01000015 from typeref`) | Added `typeref` token pattern to `TypeLoadRegex` |
| **2** | `ApiMissingFromGameProfileIsNotTreatedAsStripping` | False positive BCL stripping when a .NET 2.0 game (e.g., Cuphead) requested a .NET 4.6+ API (`Array.Empty`) | Classified as profile mismatch if game `mscorlib` major version < 4 (currently checks `Array.Empty` only) |
| **3** | `BepInEx5FatalLineIsLoaderBootstrap` | Unrecognized BepInEx 5 log header (`[Fatal  :   BepInEx]`) | Added `\[Fatal\s*:\s*BepInEx\]` pattern to `LoaderBootstrapRegex` |
| **4** | `MissingNuGetPackageShippedByModIsNotTransplantCandidate` | False positive missing BCL for NuGet libraries mods must bundle (`System.Runtime.CompilerServices.Unsafe`, etc.) | Excluded NuGet-only assembly list and Version 5–9 assemblies from transplant candidates (see Section 3 #13 below) |
| **5** | `Il2cppEngineIcallIsNotLabelledGameCodeByNameGuess` | Engine icalls like `VideoPlayer::set_url` matched `GameCodeStripping` due to containing "Player" | Classified `in the il2cpp runtime` as native issue; excluded `VideoPlayer`, `UnityEngine`, `::`, etc. from game-code heuristic |
| **6** | `ReferenceAssemblyDonorIsRejected` | Compile-metadata-only Reference Assemblies accepted when specified as Donor | Abort entire transplant before writing if `ReferenceAssemblyAttribute` is present |
| **7** | `RestoreDoesNotRevertFilesChangedAfterTransplant` | Files updated by Steam after transplant were blindly overwritten by older backup | Recorded `ReplacedFiles` in manifest and only restore those files (note: add-only transplants see Section 3 #7 below) |
| **8** | `RollbackAfterUnbackedSecondTransplantDoesNotLeaveMixedState` | Partial rollback leaving mixed state when restoring older backup after an unbacked 2nd transplant | Disabled restore button for older backups if a transplant ran without a backup |
| **9** | `JunctionedGameFolderIsNotSilentlyDropped` | Game folders linked via Junction/Symlink silently dropped from search results | Skip while recording in warning list |
| **10** | `PlayerLogIsFoundInLocalLow` | `Player.log` under `%USERPROFILE%\AppData\LocalLow` outside game folder not found | Linked LocalLow logs using company/product names from `*_Data/app.info` |
| **11** | `ReadOnlyFileTransplantAndRestoreCanSucceed` | `UnauthorizedAccessException` crash when copying/deleting files marked ReadOnly by Steam integrity | Auto-clear ReadOnly attribute via `EnsureWritable` / `SafeDelete` before write/delete |
| **12** | `AsyncViewModelScanningAndTransplantWork` | UI freezing and missing async status during large assembly comparisons and transplants | Added `ScanAsync`, `ExecuteTransplantAsync`, `RestoreLastBackupAsync` with status bindings |
| **13** | `InvalidFieldTypeExceptionIsDiagnosedCorrectly` | Unclassified Mono runtime instance field type resolution failure (`TypeLoadException: Invalid type ... for instance field ...`) | Added `InvalidFieldTypeRegex` and accurately distinguished BCL vs. game code types |
| **14** | `ManualOrigBackupIsDetected` | Hard to identify already-transplanted games when manual `.dll.orig` backups existed | Real-time detection of `.orig` presence in discovery & comparison services with badge/note |
| **15** | `FindBackupsReturnsValidEntries` | Unable to view or selectively restore historical backup points after restarting the app | Implemented `FindBackups` scanning `.bcl-backup.json` in parent directory with point-in-time restore |
| **16** | `IncludeMissingCriticalBclSelectionWorks` | Core BCLs absent from the game (e.g., `System.Core.dll`) omitted from recommended selection | Added `IncludeMissingCriticalBcl` option for one-click selection of missing core BCLs |
| **17** | `InnerExceptionInOneLineCrashLogIsExtractedAndDiagnosed` | Root BCL deficiency missed inside single-line wrapper exceptions (`TypeInitializationException ---> MissingMethodException`) | Prioritized extracting inner exceptions after `--->` in `TryMatchCrashLine` and expanded regexes |
| **18** | `SideBySideSymbolComparisonDetectsStrippingDifference` | Inspected only game assembly, unable to verify whether symbol actually existed in donor | Added `CompareMemberBetweenAssemblies` to inspect both sides and diagnose stripping resolvability |
| **19** | `SymbolSearchInspectsPropertiesAndFields` | Symbol search only checked methods, missing stripped properties/fields/events | Exhaustive check of `type.Properties`, `type.Fields`, `type.Events` plus `::` normalization |

---

## 2. Fixed in the 2026-09-24 Audit

| Area | Original Symptom | Fix |
|---|---|---|
| Stripping Detector | 14 samples were APIs games also used and survived stripping, marking games where mod loaders failed as "Pass". Missed 15 of 26 installed games lacking `GetPEKind`, and marked original (`.orig`) files of already-transplanted Neon Abyss and In Falsus Demo as "Pass" | Added `Module.GetPEKind`, `TypeInfo.GetDeclaredMethod`, `TypeInfo.get_DeclaredMethods` (17 samples total). `TypeInfo` applies only to `mscorlib` 4.x. Re-scan yielded 0 missed games and 0 new false positives ([STRIPPING_RESULTS.en.md](../STRIPPING_RESULTS.en.md)) |
| Log Analyzer | Real MelonLoader crash `TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed` classified as "Unknown / Not transplant target" | Added `VTable setup of type ... failed` pattern. Classifies `System.*` types as transplant candidates and directs user to check `GetPEKind` & `TypeInfo` in Detection tab. Third-party types remain withheld |

---

## 3. Fixed in the 2026-09-30 Automation Update

Fixed while tracing a real-world issue (`Saga of Yurina`, Unity 6000.3.14f1) where pasting the game folder produced no result:

| Area | Original Symptom | Fix |
|---|---|---|
| Path Input | Pasting the game install folder did nothing because the field only accepted `..._Data\Managed` | `GameDiscoveryService.ResolveBclDirectory` resolves game folder, `*_Data`, `Managed`, executable path, or quoted paths to `Managed`. Displays reasons for IL2CPP or multiple Managed candidates |
| Comparison Tab | "Select all missing DLLs" also picked donor third-party DLLs (`ZLinq.dll`, etc.), while stripped files showed as "Content differs" and were skipped | Added **[Auto-Select Recommended BCL]** based on `IsRecommended` (larger BCL on donor side). Missing toggle applies only to BCL names |
| Compare & Transplant | Donor's `Assembly-CSharp.dll` and `UnityEngine.*.dll` could be checked and transplanted | `CanTransplant` is false when `BclAssemblyCatalog.IsGameOrEngineCode` matches |
| Comparison Tab | File sizes were hidden so stripping wasn't visible at a glance, and BCLs were buried among hundreds of donor DLLs | Display size changes (`2,729,472B → 4,632,064B`), enable "Show BCL assemblies only" by default, sort recommended/core BCLs first |
| Classification | Core BCL list lacked `Mono.Security.dll`, `System.Configuration.dll`, `System.Xml.Linq.dll`, while NuGet packages like `System.Memory.dll` were treated as BCLs | Centralized classification in `BclAssemblyCatalog` using an allowlist (excluding NuGet & game code) |

---

## 4. Fixed in the 2026-11-20 Improvements & Bottleneck Resolution

| Area | Original Symptom | Fix |
|---|---|---|
| Restore Safety | Restoring an add-only transplant (`ReplacedFiles` empty, only `AddedFiles`) overwrote all `Files`, reverting game code updated by Steam after transplant | If either `AddedFiles` or `ReplacedFiles` is non-empty, treat as transplant backup: remove only added DLLs and restore only replaced files (`BclTransplantService.RestoreBackup`) |
| Log Analysis (.NET 10+) | `Version=[5-9]\.` regex failed to filter `Version=10.0.0.0` and higher | Expanded to `Version=(?:[5-9]\|[1-9]\d+)\.` to exclude all .NET 5+ (`CrashLogAnalyzerService.HasBclEvidence`) |
| Log Analysis Priority | Earlier harmless/inconclusive exceptions (`FileLoadException`, etc.) masked later real BCL deficiencies (`MissingMethodException`, `VTableSetup`) | Applied priority across all matched candidates (BCL deficiency > Game/ABI/Native > Bootstrap > Inconclusive) to select the decisive cause (`CrashLogAnalyzerService.Analyze`) |
| Game Discovery | Leftover `*_Data` empty folders from uninstalled games appeared as "Missing BCL file" | Treat as leftover folder and exclude if `Managed`, IL2CPP metadata, `UnityPlayer.dll`, and `*.exe` are all absent (`GameDiscoveryService.InspectGame`) |
| UI Text | Header said "Unity / IL2CPP mod loader BCL stripping diagnosis", contradicting Mono-only scope | Corrected to "Unity Mono mod loader BCL stripping diagnosis & safe transplant assistant" (`Views/MainWindow.axaml`) |
| Perf: Log Tail Read | `ReadLogTail` read from start to end trimming the front on each chunk—O(N²) bottleneck | When `stream.CanSeek`, seeks `maxCharacters * 4 + 4096` bytes from EOF aligned to UTF-8 boundaries in O(maxCharacters) (`GameDiscoveryService.ReadLogTail`) |
| Perf: Dir Comparison | `CompareDirectories` ran sequentially with `ReadingMode.Immediate` and hashed SHA-256 even when sizes differed | Switched to `ReadingMode.Deferred`, skip SHA-256 on size mismatch, parallelized via `Parallel.For` (`BclAssemblyInspectorService`) |
| Perf: Bulk Game Scan | `GameDiscoveryViewModel.DiscoverAsync` scanned games sequentially on a single thread | Parallelized thread-safe `BclStrippingDetectorService` with `Parallel.For` (up to 8 threads) (`GameDiscoveryViewModel.DiscoverAsync`) |
| Build Quality | `xUnit1031` synchronous blocking warning in `BugReproTests.cs` | Converted to `async Task` + `await session.Dispatch(...)`, achieving 0 build warnings |

---

## 5. Needs Review (Remaining Known Issues, Unfixed)

| # | Area | Issue | Location |
|:---:|---|---|---|
| **1** | Donor Selection | Auto donor search inspects only `mscorlib`. Candidates still appear even if other BCLs (`System.Core.dll`, etc.) in the donor are stripped, and engine (`mono-2.0-bdwgc.dll`) compatibility is not verified (relies solely on same LTS line). "Set as Donor for Comparison" still passes the path with zero checks | `DonorSearchService`, `GameDiscoveryViewModel.UseAsDonor` |
| **2** | Auto Selection | Recommendation criterion is "donor file is larger." Cases where file size is equal or smaller yet specific APIs are stripped are missed. Core BCLs absent from the game are listed only without auto-selection | `BclAssemblyInspectorService.CompareDirectories` |
| **3** | Detection / Compare | Does not read manual `.dll.orig` backups, so the original state of an already-transplanted game cannot be checked inside the app | `BclStrippingDetectorService`, `BclAssemblyInspectorService` |
| **4** | Diagnosis Scope | Does not diagnose stripped third-party DLLs bundled with a game (e.g., `ZString.dll`). Detector checks only `mscorlib` and `System.Core`; log analyzer withholds non-`System.*` VTable errors. Does not recognize `Invalid type ... for instance field` format | `BclStrippingDetectorService`, `CrashLogAnalyzerService` |
| **5** | Refactoring Candidates | `CrashLogAnalyzerService.IsGameSpecificMember` uses substring heuristics (`game`, `player`, `stage`), risking misclassification. `ClassifyCrash` also has long branches that could be split into per-exception handlers. Expand regression tests before changing behavior | `CrashLogAnalyzerService` |
| **6** | Backup Overhead | Transplant backup copies every top-level file in `Managed` and re-reads to hash them. Copying only replaced DLLs would reduce overhead, but was deferred as it changes general snapshot restore semantics | `BclTransplantService.CreateBackup` |

### Performance Improvement History (2026-11-23 Audit & 2026-11-26 v1.1.0)
* `GameDiscoveryService.Discover`: Runs game folder checks (`InspectGame`) in parallel (up to 8). Path collection/dedup stay sequential; results and warnings are sorted to keep deterministic output order.
* `DonorSearchService.Find`: Populates detailed `mscorlib` analysis for top 30 candidates in parallel into cache before ranking sequentially, preserving identical results.
* `GameDiscoveryService.InspectGame`'s `app.info` read narrowed empty `catch` blocks to IO/permission errors.
* `BclTransplantService`: `EnsureWritable` and `SafeDelete` prevent write/delete failures from ReadOnly attributes, hardening against Steam updates.
* `AssemblyDiffViewModel` & `TransplantViewModel`: Added `ScanAsync()`, `ExecuteTransplantAsync()`, `RestoreLastBackupAsync()` with `IsScanning` / `IsTransplanting` bindings to prevent UI freezing during large comparisons and transplants.

---

## 6. Future Architecture & UI/UX Improvement Roadmap

### 🔎 Auto Donor Search (Implemented · `DonorSearchService`)
* Collects games with close patch versions on the same Unity LTS line plus Unity Editor Mono profiles, prioritizing those with intact `Module.GetPEKind` and the most `mscorlib` methods. Matching `mono-2.0-bdwgc.dll` size is not used as a criterion since it does not imply identical engines.
* Reads Unity version from `UnityPlayer.dll` version resource → embedded strings in `*_Data/globalgamemanagers`. Candidates from different LTS lines or unreadable versions do not auto-fill paths.
* Remaining task: Compare `Managed` folders of chosen donor and target by size to **propose the exact file list to replace** (currently sets only the donor folder, while file selection happens in the Comparison tab).

### 🚀 Async I/O Migration (Preventing UI Freezes)
* Convert `AssemblyDiffViewModel.ScanCommand` and `TransplantViewModel.ExecuteTransplantCommand` from `[RelayCommand]` to `AsyncRelayCommand` (`Task.Run`).
* Hook up a `ProgressBar` and `CancellationToken` so the UI stays responsive when processing games with many files.

### 📁 Folder Picker Dialog (`FolderPicker`)
* Bind Avalonia's `TopLevel.GetTopLevel(this).StorageProvider.OpenFolderPickerAsync()` to eliminate tedious manual path typing.
* Persist history/favorites of recently used Donor BCL and game paths.

### 🛡️ Multi-Backup Manager (Backup History Manager)
* Currently only the latest backup path is kept in memory. Scan `.bcl-backup.json` files in parent directories to visualize backup timestamp, copied file count, and target path in a table.
* Provide a snapshot restore UI to roll back to any chosen point in time.
