[한국어](../docs/03-crash-diagnosis-and-patterns.md) · [English](../docs-en/03-crash-diagnosis-and-patterns.md) · [日本語](../docs-ja/03-crash-diagnosis-and-patterns.md) · [简体中文](../docs-zh-CN/03-crash-diagnosis-and-patterns.md)

> 本文档为韩语原版的翻译。

# 03. 崩溃日志诊断模式 (Crash Diagnosis & Patterns)

## 1. 概述
在 MelonLoader 或 Unity 引擎发生崩溃时，分析日志文件（`MelonLoader/Latest.log`、`Player.log` 等）以判定崩溃的根本原因，并立即识别**“该问题是否可通过 BCL 移植解决”**。

---

## 2. 崩溃分类标准 (`CrashCategory`)

仅根据整个日志中**第一条匹配模式的行**进行判定。分类名称对应代码中的 `CrashCategory` 枚举值。

```mermaid
graph TD
    A[第一条匹配行] --> B{异常模式}
    B -->|MissingMethod / TypeLoad / VTable setup| C{目标类型或程序集}
    C -->|il2cpp runtime icall| K[NativeOrJniIssue<br>不可移植]
    C -->|Assembly-CSharp 等游戏代码名| E[GameCodeStripping<br>不可移植]
    C -->|System.* / mscorlib / netstandard| D[BclStrippedApi<br>移植候选]
    C -->|第三方/模组类型、NuGet 包、Version 5~9| U[NormalOrUnknown<br>暂缓判定]
    B -->|FileNotFound| F{缺失的程序集}
    F -->|System.* BCL| G[BclMissingAssembly<br>移植候选]
    F -->|第三方库 / 模组| U
    B -->|FileLoad| U
    B -->|BadImageFormat| I[InteropAbiMismatch<br>32/64位不匹配或文件损坏]
    B -->|MelonLoader Bootstrap Failure / BepInEx Fatal| J[LoaderBootstrap]
    B -->|SIGSEGV / Native| K
```

* 若已知游戏 `Managed` 路径（检测标签页中的“分析最新日志”），还会检查 `mscorlib` 版本。在 `mscorlib` 2.x 游戏中报缺少 `Array.Empty` 等 `.NET 4.6+` API 的错误属于配置文件差异而非裁剪，因此会改判为 `NormalOrUnknown`。
* 游戏代码与否通过名称启发式（是否包含 `game`、`player`、`controller` 等）判断，存在误判可能。

---

## 3. 主要异常签名与正则分析

### 1) `MissingMethodException`（方法缺失）
* **BCL 裁剪示例**：
  ```text
  [MelonLoader] [ERROR] System.MissingMethodException: Method not found: 'System.Collections.Generic.IEnumerable`1<!!0> System.Linq.Enumerable.Select(...)'
  ```
  - **诊断**：`System.Linq.Enumerable` 是核心 BCL 类，Unity 构建器可能因判定其方法未被使用而将其移除。应用会显示为“可能为 BCL API 或依赖不匹配”。
  - **解决方案**：考虑将完整的 `System.Core.dll` 作为移植候选。由于也可能是版本不匹配，请结合 `[裁剪游戏检测]` 标签页的扫描结果一起判断。
* **BepInEx 6 实测示例**：
  ```text
  System.MissingMethodException: void System.Reflection.Module.GetPEKind(System.Reflection.PortableExecutableKinds&,System.Reflection.ImageFileMachine&)
  ```
  - 正常 `mscorlib` 中必定存在的方法。原因是 `mscorlib` 遭到裁剪，因此需要连同 `mscorlib` 一起移植。
* **游戏代码裁剪示例**：
  ```text
  System.MissingMethodException: Method not found: 'PlayerController.get_Health'
  ```
  - **诊断**：缺失的是游戏自有代码（`Assembly-CSharp`）的成员，只靠替换 BCL 无法解决。需要修改模组代码或分析原版游戏二进制文件。

### 2) `TypeLoadException`（类型加载失败）
支持 Mono 运行时特有的基于 token 的错误格式：
* **标准格式**：
  ```text
  System.TypeLoadException: Could not load type 'System.Linq.Expressions.Expression' from assembly 'System.Core, Version=4.0.0.0...'
  ```
* **Mono Token 格式**：
  ```text
  System.TypeLoadException: Could not resolve type with token 01000015 from typeref (expected class 'System.Linq.Expressions.Expression' in assembly 'System.Core, ...')
  ```
  - **诊断**：BCL 程序集本身存在，但内部的类型定义（Type Definition）被整个删掉了。归类为移植候选（Candidate）。

### 3) `VTable setup of type ... failed`（MelonLoader 实测）
* **BCL 裁剪示例**（被裁剪的 Mono 游戏，MelonLoader 0.6.6 / 0.7.3 实测）：
  ```text
  System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed
  ```
  - **诊断**：并非异常中提到的类型本身不存在，而是其父类 `mscorlib` 中的 `System.Reflection.TypeInfo` 虚方法被裁掉，导致无法建立 VTable（被裁剪的原版中 17 个 public 方法仅剩 2~3 个）。归类为移植候选（`BclStrippedApi`），并引导用户在 `[裁剪游戏检测]` 标签页检查 `Module.GetPEKind` 与 `TypeInfo` 缺失情况。
  - 即使嵌套在 `Could not load type of field ... due to: VTable setup of type ... failed` 等其他消息中也能识别。
* **第三方库示例**（非 BCL 目标）：
  ```text
  System.TypeLoadException: VTable setup of type Cysharp.Text.Utf16ValueStringBuilder failed
  ```
  - 非 `System.*` 类型暂缓判定（`NormalOrUnknown`）。可能是随游戏打包的第三方 DLL（如 `ZString.dll`）被裁剪，本工具暂不单独诊断此类情况。

### 4) `FileNotFoundException`（程序集缺失）
* **BCL 程序集缺失**：
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'System.Data, Version=4.0.0.0...'
  ```
  - 游戏的 `Managed` 目录中根本未分发该 BCL 文件。可考虑从供体复制该程序集。`System.Runtime.CompilerServices.Unsafe`、`System.Memory` 等 NuGet 包程序集以及 Version 5~9 程序集（.NET 5~9）应由模组自行随包附带，因此排除在移植候选之外。
* **外部依赖缺失（非 BCL 目标）**：
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'Newtonsoft.Json, Version=13.0.0.0...'
  ```
  - 模组作者遗漏了本应随 `UserLibs` 或模组包附带的第三方库。不属于 BCL 移植目标。

### 5) `BadImageFormatException`（位数不匹配或文件损坏）
* 向 64 位游戏进程放入 32 位模组 DLL，或反过来在 32 位进程中加载 64 位二进制文件时会触发。需要检查程序集的构建目标架构（x86/x64）。
