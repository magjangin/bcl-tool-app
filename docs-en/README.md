[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> This is a translation of the Korean document.

# BCL Porting & Mod Crash Assistant Technical Documentation

**BCL Porting & Mod Crash Assistant** is a dedicated tool designed to detect **Managed Code Stripping and missing BCL (Base Class Library)** issues that occur when applying mod loaders such as MelonLoader and custom mods to Unity (Mono / IL2CPP) games, and to safely transplant and restore assemblies.

---

## 📚 Table of Contents

1. [**01. Tool Overview & Architecture**](./01-tool-overview-and-architecture.md)
   - App structure & tech stack (.NET 8, Avalonia UI, Mono.Cecil)
   - Detailed design of the 4 core modules (Detection, Diagnosis, Comparison, Transplant)
2. [**02. MelonLoader BCL Stripping Guide**](./02-melonloader-bcl-stripping-guide.md)
   - How Unity Managed Code Stripping works
   - BCL deficiency mechanisms during MelonLoader bootstrap and mod loading
   - Donor BCL selection criteria & safe transplant practical workflow
3. [**03. Crash Diagnosis & Patterns**](./03-crash-diagnosis-and-patterns.md)
   - Classification criteria for `MissingMethodException`, `TypeLoadException`, `FileNotFoundException`
   - Distinguishing missing BCL vs. stripped game code (`Assembly-CSharp`)
   - Modern MelonLoader log patterns & native crash handling
4. [**04. Safety, Backup & Integrity**](./04-safety-backup-and-integrity.md)
   - `.bcl-backup.json` manifest structure
   - SHA-256 hash verification & disk link (Junction/Symlink) protection
   - Automatic rollback & restoration mechanism on transplant failure
5. [**05. Known Issues & Roadmap**](./05-known-issues-and-improvements.md)
   - 10+ resolved regression tests and remaining issues found in the 2026-09-24 audit
   - Improvement roadmap: async I/O migration, FolderPicker UI, multi-backup manager, etc.

---

## ⚡ Quick Start

### Build & Test
```powershell
# Run unit tests (includes option to suppress Avalonia product telemetry exception)
dotnet test BclToolApp.sln --no-restore -p:UsedAvaloniaProducts= -v:minimal

# Run release build
dotnet run --project BclToolApp.csproj -c Release
```

### Recommended Default Workflow
```mermaid
flowchart LR
    A[1. Detect Stripped Games] --> B[Auto-scan Steam & static check of 17 sample APIs]
    B --> C{Stripping suspected?}
    C -->|Yes| D[Set as target game]
    C -->|No / Manual check| E[Diagnose crash log]
    E --> F[2. Compare Assemblies]
    D --> F
    F --> G[Auto-prepare: resolve path → find donor → compare → check recommended BCL]
    G --> H[3. Execute Safe Transplant]
    H --> I[Create auto backup -> SHA-256 verified transplant]
```
