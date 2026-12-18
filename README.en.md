[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

<p align="center">
  <img src="Assets/app-icon.png" width="128" height="128" alt="BCL Tool App Logo" />
</p>

# BCL Porting & Mod Crash Assistant (BCL Tool App)

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0%20LTS-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia UI 12](https://img.shields.io/badge/Avalonia%20UI-12.2-purple?logo=avalonia)](https://avaloniaui.net/)
[![Release](https://img.shields.io/badge/Release-v1.3.0-blue)](https://github.com/magjangin/bcl-tool-app/releases)
[![Tests](https://img.shields.io/badge/Tests-114%20passed-brightgreen)](#3-run-the-tests-105-tests-all-green)

A cross-platform GUI desktop tool that safely detects, diagnoses and repairs (transplants), offline, the missing BCL (Base Class Library: `mscorlib.dll`, `System.Core.dll`, etc.) pieces and the mod loader bootstrap failures/crashes caused by Unity's **Managed Code Stripping** when modding Unity games (MelonLoader, BepInEx, etc.).

---

## 🌟 Key features

- **Pure static analysis (`Mono.Cecil`)**: Inspects PE assembly metadata, types and method signatures safely offline, without ever running the game binaries.
- **SHA-256 integrity and automatic rollback**: When transplanting files, a backup based on the original files' hashes (`.bcl-backup.json`) is created automatically, and if an error occurs during copying or verification fails, the replaced files are reverted. This only covers errors while the app is running; it is not a transaction that also survives a forced shutdown or a power loss.
- **Responsive modern desktop UI**: Provides a lightweight, intuitive interface built on Avalonia UI 12 + CommunityToolkit.Mvvm.

---

## 🛠️ Core functions (four modules)

### 1. 🔍 Automatic detection of stripped games (`Game Discovery & Stripping Detector`)
- Scans Steam libraries (`libraryfolders.vdf`, Windows registry) to find installed Unity Mono games automatically.
- Statically checks with Cecil whether **17 sample APIs** exist in `mscorlib.dll` and `System.Core.dll` to pick out games suspected of being stripped. It looks both at the `Module.GetPEKind` and `TypeInfo` virtual methods on which mod loaders actually fail, and at general BCL APIs (Activator, Reflection, DynamicMethod, ILGenerator, LINQ, Expression, etc.). The `TypeInfo` sample applies only to the .NET 4.x profile (mscorlib 4.0).
- Compares not only method names but also the number of generic arguments and the parameter type signatures, so it accurately detects cases where only a specific overload was removed.

### 2. 🩺 Crash log analyzer (`Crash Log Analyzer`)
- Parses stack traces from MelonLoader (`Latest.log`), BepInEx (`LogOutput.log`) and Unity `Player.log`.
- Automatically classifies missing BCL members (`MissingMethodException`, `TypeLoadException`, MelonLoader's `VTable setup of type ... failed`, `FileNotFoundException`), engine-internal icalls, mod loader bootstrap failures and runtime profile mismatches (.NET 2.0 vs .NET 4.6+), and provides tailored fix guides.

### 3. ⚖️ Assembly diff tool (`Assembly Diff Inspector`)
- **⚡ Auto prepare (all at once)**: Just paste the game installation folder path and press one button, and it goes through ① resolving the `Managed` path (recognizes `*_Data`, the executable and quoted paths) → ② automatic donor search → ③ directory comparison → ④ automatically checking the BCL files to replace. All that's left is to run it in the [3. Safe Transplant] tab (`3. 안전 이식`).
- **Automatic donor search**: Reads the target game's Unity version (the `UnityPlayer.dll` version resource or `*_Data/globalgamemanagers`) and its mscorlib profile, then ranks donors among installed games and Unity Editor Mono profiles that are **on the same LTS line · have an intact mscorlib (has `Module.GetPEKind`, highest method count) · are close in patch version**. Only candidates on the same LTS line are applied automatically; candidates on a different line or with an unconfirmed version are only shown in the list.
- **Automatic selection of recommended BCL files**: Only checks BCL files that are more complete on the donor side (e.g. `mscorlib.dll 2,729,472B → 4,632,064B`). The donor game's `Assembly-CSharp.dll` and `UnityEngine.*.dll` can never be transplanted, and NuGet packages such as `System.Memory.dll` are not treated as BCL.
- Shows the DLL lists of the target and the donor, versions, file size changes and SHA-256 hash differences in a table; by default only BCL assemblies are shown (so they don't get buried among the hundreds of DLLs in the donor game).
- Supports symbol search by type/method signature, so you can instantly check whether a specific API exists in both assemblies.

### 4. 🛡️ Safe transplant and restore (`Safe Transplant & Restore`)
- Safely copies/transplants intact BCL DLLs from the donor game into the target game.
- Automatically backs up the target game's original state, together with metadata, before transplanting.
- If an error occurs during transplanting, it automatically rolls back to the previous state immediately, and the original can be restored with one click.
- A transplant backup reverts only the files that were actually replaced and removes only the newly added DLLs (including transplants that only added files), so it does not touch game code changed by a Steam update after the transplant (`Assembly-CSharp.dll`, etc.).

---

## 🧱 Tech stack and architecture

| Component | Tech stack | Description |
|---|---|---|
| **Runtime framework** | **.NET 8 (LTS)** | High-performance file I/O and the latest C# language features |
| **UI framework** | **Avalonia UI 12** | Cross-platform XAML desktop UI (Fluent Theme) |
| **MVVM pattern** | **CommunityToolkit.Mvvm** | Clean architecture based on `[ObservableProperty]` and `[RelayCommand]` |
| **Static analysis engine** | **Mono.Cecil 0.11.6** | PE assembly metadata analysis without running the game |
| **Unit tests** | **xUnit + Avalonia.Headless** | Non-headless unit tests and UI headless session tests (105 tests) |

---

## 🚀 How to build and run

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later

### 1. Clone the repository
```bash
git clone https://github.com/magjangin/bcl-tool-app.git
cd bcl-tool-app
```

### 2. Build the project
```powershell
dotnet build BclToolApp.sln -c Release
```

### 3. Run the tests (105 tests, all green)
```powershell
dotnet test BclToolApp.sln -p:UsedAvaloniaProducts= -v:minimal
```

### 4. Run the application
```powershell
dotnet run --project BclToolApp.csproj
```
Or run the built executable directly:
`bin\Release\net8.0\BclToolApp.exe`

---

## 📖 Documentation

For detailed architecture and modding guides, see the [`docs-en/`](docs-en/) folder:
- [01. Tool overview and architecture](docs-en/01-tool-overview-and-architecture.md)
- [02. MelonLoader BCL stripping guide](docs-en/02-melonloader-bcl-stripping-guide.md)
- [03. Crash diagnosis and pattern analysis](docs-en/03-crash-diagnosis-and-patterns.md)
- [04. Safe backup and integrity management](docs-en/04-safety-backup-and-integrity.md)
- [05. Known issues and improvement roadmap](docs-en/05-known-issues-and-improvements.md)
- [Stripping scan results for 813 installed Unity games](STRIPPING_RESULTS.en.md)

---

## ⚠️ Notes

1. **Mono-only analysis**: This tool's BCL checks target Unity games on the **Mono** runtime. IL2CPP builds are precompiled to C++, so AOT stripping cannot be repaired just by copying managed DLLs.
2. **Even an automatically found donor needs a final human check**: [Automatic donor search] (`도너 자동 찾기`) filters candidates by Unity LTS line, patch distance and mscorlib integrity, but it does not verify whether the engine binaries are actually compatible (even within the same line, `mono-2.0-bdwgc.dll` differs by megabytes). Even after automatic application, check the reasons given for each candidate and keep the pre-transplant backup. The criteria and measured cases are in [02. Stripping guide](docs-en/02-melonloader-bcl-stripping-guide.md#4-donor-bcl-selection-tips--precautions).
3. **Be careful replacing mscorlib**: `mscorlib.dll` is tightly coupled to the runtime engine (Mono), so using a donor whose engine does not match can stop the game from starting. However, most mod loader crashes originate in mscorlib, so replacing only the auxiliary DLLs often does not fix the problem.
