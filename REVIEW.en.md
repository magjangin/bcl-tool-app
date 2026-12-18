[한국어](REVIEW.md) · [English](REVIEW.en.md) · [日本語](REVIEW.ja.md) · [简体中文](REVIEW.zh-CN.md)

> This is a translation of the Korean document.

# BCL Transplant App Code Review & Improvements

Review Date: 2026-09-09

> This is a snapshot record as of 2026-09-09. The project was subsequently moved to a Git repository and underwent continuous inspection and improvements (v1.3.0 release, bidirectional symbol comparison, inner-exception parsing, multi-backup history, `.orig` detection), increasing the test suite to 114 tests. See [README](README.en.md) and [05. Known Issues](docs-en/05-known-issues-and-improvements.md) for current status and remaining issues.

## Review Scope

Reviewed all 3 Services, 5 ViewModels, 2 Models, Views and startup code, AXAML, solution/project/manifest/`.gitignore`, and all existing tests. Verified icon file presence and dimensions. Generated code in `bin`/`obj` and external libraries were excluded from source review. This working folder did not contain a Git repository at the time.

## Fixed Issues

| Priority | Previous Issue | Fix & Verification |
|---|---|---|
| High | New DLLs remained after rollback | Recorded newly added DLLs in the backup manifest and removed them on restore; unrelated extra files and subfolders are preserved |
| High | Second-granularity backup name collision overwrote originals | Unique paths including a GUID, zero-overwrite backups |
| High | Partial transplant state on mid-copy failure | Read and validate all inputs first; on write failure, restore previous contents of modified targets and report any restore failure |
| High | Arbitrary paths / unmanaged DLL input accepted | Only plain DLL filenames allowed; path traversal, same-folder, symlink/junction paths, and corrupted assemblies rejected |
| High | Restoring into a different game after changing game path | Recorded and validated absolute target path in backup; VM preserves the backup-time path |
| High | Corrupted backups copied blindly | SHA-256 verification performed on all original backups before writing |
| High | Same version treated as exact match; failed analyses treated as matching | Binary SHA-256 comparison; separated content-diff and analysis-failed states |
| Medium | Non-existent game path shown as all missing | Mandatory validation of both folders with error display |
| Medium | Transplanting with previous scan's checkboxes after path change | Reset results, selections, and symbol results on path change |
| Medium | Cannot select row for symbol inspection | Bound `ListBox.SelectedItem` with dedicated scrolling |
| Medium | Select-all toggle not reflected in checkboxes | Applied `ObservableObject` / `ObservableProperty` |
| Medium | Empty query or substring marked as symbol found | Exact type/method name or full Cecil signature search, including nested type traversal |
| High | Third-party dependencies diagnosed as BCL transplant targets | Withholds judgment without explicit BCL name evidence; distinguishes `FileLoadException` from missing files |
| Medium | Normal `libmono.so` loading log misclassified as crash | Removed naive library-name matching |

Missing DLLs are no longer auto-checked. Items with no Donor or failed analysis have transplant checkboxes disabled. A filename specifies what to copy, not a certification that it is a safe BCL.

## Remaining Improvements & Recommended Order

1. **Runtime/profile pre-checks (High)**: Currently only checks whether a DLL is managed; it does not guarantee compatibility of Mono/IL2CPP, Unity version, `AssemblyName`/`PublicKeyToken`, referenced dependencies, API signatures, or execution architecture. The transplant plan screen needs to show target/donor runtimes, change list, missing dependencies, and core DLL risks up front—especially treating `mscorlib` as a separate review item.
2. **Interruption resilience (High)**: Current automatic rollback recovers from exceptions while the process is alive; it is not transactional against process kill, power loss, or concurrent external file modifications. Disk staging, atomic file replacement, persistent operation journaling, and recovery on next launch are needed. Copying and restoring assume exclusive access.
3. **Async operations & progress (Medium)**: Scan/Search/Transplant/Restore run on the UI thread and can look frozen on large folders. Implement `AsyncRelayCommand`, progress reporting, read-phase cancellation, and duplicate-execution locks during writes. Since file contents are currently held in memory, a disk-based journal is more suitable for large workloads.
4. **Backup management (Medium)**: Needs post-restart backup selection UI, manifest schema versioning, configurable backup storage location, and disk space checks. Legacy backups without a manifest from older versions are rejected by the new auto-restore and must be inspected and copied manually. Backups only preserve top-level files, not full subfolder snapshots. A failed backup creation can leave an incomplete folder.
5. **Diagnostic precision (Medium)**: Uses first-match exception and name heuristics. Needs all exception candidates with evidence lines and confidence scores, inner-exception chaining, token-format `TypeLoad`, type forwarding/generics/overloads, and cross-checking against actually loaded modules. Game code stripping vs. version mismatch also remains ambiguous in some cases. Regex timeouts were added, but huge-log handling and timeout UI handling need further work.
6. **UI polish (Low)**: Folder/log file pickers, line wrapping for long paths/method names, responsive layout for small windows, consistent dark theme colors, and replacing the default Avalonia icon.
7. **Distribution verification (Medium)**: Run tests in CI and maintain a manual transplant/boot/restore test matrix against isolated samples per game/runtime. Current tests do not certify game compatibility.

Per Unity documentation, IL2CPP AOT-compiles managed assemblies into C++ and native binaries. Therefore, diagnostic messages reflect the limitation that missing AOT-compiled game code cannot be recovered by copying Managed DLLs alone. [Unity IL2CPP Documentation](https://docs.unity3d.com/cn/2022.3/Manual/IL2CPP.html)

## Tests

- Added filesystem, Cecil-generated DLL, and ViewModel regression tests on top of the 3 existing log tests.
- Tests use unique temporary directories only and never modify real game DLLs.
- Coverage: replacement / new transplant / rollback, backup collision / integrity / target path, invalid inputs, mid-copy and restore failures, duplicate targets, comparison states, symbol search, binding notifications / path changes, misdiagnosis regressions.
- Direct GUI interaction and real game booting were not performed. AXAML is verified via build.

Run:

```powershell
dotnet test BclToolApp.sln --no-restore -p:UsedAvaloniaProducts= -v:minimal
dotnet test BclToolApp.sln --no-restore -c Release -p:UsedAvaloniaProducts= -v:minimal
```

Clearing `UsedAvaloniaProducts` avoids a permission error from Avalonia's build telemetry task trying to write to user AppData in this environment. App compilation and tests still run normally. On a fresh environment without cached packages, run `dotnet restore BclToolApp.sln` first.

Verification result: 38 tests passed, 0 failed in both Debug and Release (35 new test cases added over the original 3).
