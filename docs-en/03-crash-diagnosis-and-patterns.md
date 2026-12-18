[한국어](../docs/03-crash-diagnosis-and-patterns.md) · [English](../docs-en/03-crash-diagnosis-and-patterns.md) · [日本語](../docs-ja/03-crash-diagnosis-and-patterns.md) · [简体中文](../docs-zh-CN/03-crash-diagnosis-and-patterns.md)

> This is a translation of the Korean document.

# 03. Crash Diagnosis & Patterns

## 1. Overview
Analyzes log files (`MelonLoader/Latest.log`, `Player.log`, etc.) when MelonLoader or Unity crashes occur to determine the root cause and immediately identify **"whether this issue can be resolved via BCL transplant."**

---

## 2. Crash Classification Criteria (`CrashCategory`)

Classifies using **only the first matching line** across the entire log. Category names correspond to `CrashCategory` enum values in the code.

```mermaid
graph TD
    A[First Matching Line] --> B{Exception Pattern}
    B -->|MissingMethod / TypeLoad / VTable setup| C{Target Type or Assembly}
    C -->|il2cpp runtime icall| K[NativeOrJniIssue<br>Not transplantable]
    C -->|Game code names such as Assembly-CSharp| E[GameCodeStripping<br>Not transplantable]
    C -->|System.* / mscorlib / netstandard| D[BclStrippedApi<br>Transplant candidate]
    C -->|Third-party/mod type, NuGet package, Version 5~9| U[NormalOrUnknown<br>Withheld]
    B -->|FileNotFound| F{Missing Assembly}
    F -->|System.* BCL| G[BclMissingAssembly<br>Transplant candidate]
    F -->|Third-party library / mod| U
    B -->|FileLoad| U
    B -->|BadImageFormat| I[InteropAbiMismatch<br>32/64-bit mismatch or corruption]
    B -->|MelonLoader Bootstrap Failure / BepInEx Fatal| J[LoaderBootstrap]
    B -->|SIGSEGV / Native| K
```

* When the game's `Managed` path is known ("Analyze Latest Log" in the Detection tab), the `mscorlib` version is also checked. Errors in an `mscorlib` 2.x game stating that a `.NET 4.6+` API like `Array.Empty` is missing reflect a profile difference rather than stripping, so they are reclassified as `NormalOrUnknown`.
* Game-code detection uses name heuristics (checking for `game`, `player`, `controller`, etc.) and can occasionally misclassify.

---

## 3. Key Exception Signatures & Regex Analysis

### 1) `MissingMethodException`
* **BCL Stripping Example**:
  ```text
  [MelonLoader] [ERROR] System.MissingMethodException: Method not found: 'System.Collections.Generic.IEnumerable`1<!!0> System.Linq.Enumerable.Select(...)'
  ```
  - **Diagnosis**: `System.Linq.Enumerable` is a core BCL class, so the Unity builder may have stripped the unused method. The app labels this as "Possible BCL API or dependency mismatch."
  - **Resolution**: Consider transplanting a complete `System.Core.dll`. Since it can also be a version mismatch, evaluate alongside the `[Stripping Game Detection]` tab scan.
* **BepInEx 6 Empirical Example**:
  ```text
  System.MissingMethodException: void System.Reflection.Module.GetPEKind(System.Reflection.PortableExecutableKinds&,System.Reflection.ImageFileMachine&)
  ```
  - A method always present in an intact `mscorlib`. Caused by `mscorlib` stripping, so transplanting `mscorlib` is required.
* **Game Code Stripping Example**:
  ```text
  System.MissingMethodException: Method not found: 'PlayerController.get_Health'
  ```
  - **Diagnosis**: A member of game-specific code (`Assembly-CSharp`) is missing, so replacing BCLs will not fix it. Requires updating the mod code or analyzing the original game binary.

### 2) `TypeLoadException`
Supports Mono runtime's token-based error format:
* **Standard Format**:
  ```text
  System.TypeLoadException: Could not load type 'System.Linq.Expressions.Expression' from assembly 'System.Core, Version=4.0.0.0...'
  ```
* **Mono Token Format**:
  ```text
  System.TypeLoadException: Could not resolve type with token 01000015 from typeref (expected class 'System.Linq.Expressions.Expression' in assembly 'System.Core, ...')
  ```
  - **Diagnosis**: The BCL assembly exists, but the internal type definition was stripped out completely. Classified as a transplant candidate.

### 3) `VTable setup of type ... failed` (MelonLoader Empirical)
* **BCL Stripping Example** (stripped Mono game, observed on MelonLoader 0.6.6 / 0.7.3):
  ```text
  System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed
  ```
  - **Diagnosis**: Rather than the named type itself being absent, virtual methods on the parent `System.Reflection.TypeInfo` in `mscorlib` appear stripped, preventing VTable construction (only 2–3 of 17 public methods remained in stripped originals). Classified as a transplant candidate (`BclStrippedApi`) and guides the user to check `Module.GetPEKind` and `TypeInfo` in the `[Stripping Game Detection]` tab.
  - Also recognized when embedded inside another message such as `Could not load type of field ... due to: VTable setup of type ... failed`.
* **Third-Party Library Example** (Not a BCL target):
  ```text
  System.TypeLoadException: VTable setup of type Cysharp.Text.Utf16ValueStringBuilder failed
  ```
  - Non-`System.*` types are left as `NormalOrUnknown`. A third-party DLL bundled with the game (e.g., `ZString.dll`) may be stripped, which this tool does not yet diagnose separately.

### 4) `FileNotFoundException`
* **Missing BCL Assembly**:
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'System.Data, Version=4.0.0.0...'
  ```
  - The BCL file itself was not distributed in the game's `Managed` folder. Consider copying that assembly from a Donor. NuGet package assemblies like `System.Runtime.CompilerServices.Unsafe` or `System.Memory`, as well as Version 5–9 assemblies (.NET 5–9), must be bundled by the mod itself and are excluded from transplant candidates.
* **Missing External Dependency (Not a BCL target)**:
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'Newtonsoft.Json, Version=13.0.0.0...'
  ```
  - The mod author omitted a third-party library that belongs in `UserLibs` or the mod package. Excluded from BCL transplant.

### 5) `BadImageFormatException` (Bitness Mismatch or Corruption)
* Occurs when loading a 32-bit mod DLL into a 64-bit game process, or vice versa. Verify the target architecture (`x86`/`x64`) of the assembly build.
