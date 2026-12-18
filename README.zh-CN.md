[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

<p align="center">
  <img src="Assets/app-icon.png" width="128" height="128" alt="BCL Tool App Logo" />
</p>

# BCL Porting & Mod Crash Assistant (BCL Tool App)

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0%20LTS-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia UI 12](https://img.shields.io/badge/Avalonia%20UI-12.2-purple?logo=avalonia)](https://avaloniaui.net/)
[![Release](https://img.shields.io/badge/Release-v1.3.0-blue)](https://github.com/magjangin/bcl-tool-app/releases)
[![Tests](https://img.shields.io/badge/Tests-114%20passed-brightgreen)](#3-运行测试105-个测试全部通过)

这是一款跨平台 GUI 桌面工具，用于在制作 Unity 游戏模组（MelonLoader、BepInEx 等）时，离线安全地检测、诊断和修复（移植）由 Unity **托管代码裁剪（Managed Code Stripping）** 导致的 BCL（Base Class Library：`mscorlib.dll`、`System.Core.dll` 等）缺失，以及模组加载器引导失败/崩溃问题。

---

## 🌟 主要特性

- **纯静态分析（`Mono.Cecil`）**：无需直接运行游戏二进制文件，即可离线安全地检查 PE 程序集元数据、类型和方法签名。
- **SHA-256 完整性校验与自动回滚**：移植文件时会自动生成基于原文件哈希的备份（`.bcl-backup.json`），复制过程中出错或校验失败时会还原被替换的文件。这仅限于应用运行期间发生的错误，并不是能保证强制退出或断电情况的事务。
- **响应式现代桌面 UI**：提供基于 Avalonia UI 12 + CommunityToolkit.Mvvm 的轻量、直观界面。

---

## 🛠️ 核心功能（四大模块）

### 1. 🔍 自动检测被裁剪的游戏（`Game Discovery & Stripping Detector`）
- 扫描 Steam 库（`libraryfolders.vdf`、Windows 注册表），自动查找已安装的 Unity Mono 游戏。
- 使用 Cecil 静态检查 `mscorlib.dll` 和 `System.Core.dll` 中 **17 个样本 API** 是否存在，筛选出疑似被裁剪的游戏。同时检查模组加载器实际会失败的 `Module.GetPEKind`、`TypeInfo` 虚方法，以及常规 BCL API（Activator、Reflection、DynamicMethod、ILGenerator、LINQ、Expression 等）。`TypeInfo` 样本仅适用于 .NET 4.x 配置文件（mscorlib 4.0）。
- 不仅比对方法名，还比对泛型参数数量和参数类型签名，因此也能准确检测出只删除了某个特定重载的情况。

### 2. 🩺 崩溃日志诊断器（`Crash Log Analyzer`）
- 解析 MelonLoader（`Latest.log`）、BepInEx（`LogOutput.log`）和 Unity `Player.log` 的堆栈跟踪。
- 自动分类 BCL 缺失（`MissingMethodException`、`TypeLoadException`、MelonLoader 的 `VTable setup of type ... failed`、`FileNotFoundException`）、引擎内部 icall、模组加载器引导失败以及运行时配置文件（.NET 2.0 vs .NET 4.6+）不匹配，并提供针对性的解决指南。

### 3. ⚖️ 程序集对比工具（`Assembly Diff Inspector`）
- **⚡ 自动准备（一步完成）**：只需粘贴游戏安装目录路径并按下一个按钮，即可依次完成 ① 解析 `Managed` 路径（可识别 `*_Data`、可执行文件和带引号的路径）→ ② 自动查找供体（donor） → ③ 目录对比 → ④ 自动勾选要替换的 BCL，剩下的只需在 [3. 安全移植] 选项卡（`3. 안전 이식`）中执行。
- **自动查找供体**：读取目标游戏的 Unity 版本（`UnityPlayer.dll` 版本资源或 `*_Data/globalgamemanagers`）和 mscorlib 配置文件，从已安装的游戏和 Unity 编辑器的 Mono 配置文件中，按排名给出 **属于同一 LTS 系列 · mscorlib 完整（具有 `Module.GetPEKind`，方法数最多）· 补丁版本接近** 的供体。只有同一 LTS 系列的候选会被自动应用，不同系列或版本未确认的候选仅在列表中显示。
- **自动选择推荐的 BCL**：只勾选供体一侧更完整的 BCL 文件（例如 `mscorlib.dll 2,729,472B → 4,632,064B`）。供体游戏的 `Assembly-CSharp.dll`、`UnityEngine.*.dll` 完全不能移植，`System.Memory.dll` 等 NuGet 包也不视为 BCL。
- 以表格显示目标和供体的 DLL 列表、版本、文件大小变化以及 SHA-256 哈希差异，默认只显示 BCL 程序集（以免淹没在供体游戏的数百个 DLL 中）。
- 支持按类型/方法签名进行符号搜索，可立即比对特定 API 是否同时存在于两个程序集中。

### 4. 🛡️ 安全移植与恢复（`Safe Transplant & Restore`）
- 将供体游戏中正常的 BCL DLL 安全地复制/移植到目标游戏。
- 移植前自动备份目标游戏的原始状态及元数据。
- 移植过程中如发生错误，会立即自动回滚到之前的状态，也可一键恢复原始文件。
- 移植备份只还原实际被替换的文件，只删除新添加的 DLL（包括仅添加文件的移植），因此不会触及移植后因 Steam 更新而改变的游戏代码（`Assembly-CSharp.dll` 等）。

---

## 🧱 技术栈与架构

| 组成部分 | 技术栈 | 说明 |
|---|---|---|
| **运行时框架** | **.NET 8 (LTS)** | 利用高性能文件 I/O 和最新的 C# 语言特性 |
| **UI 框架** | **Avalonia UI 12** | 跨平台 XAML 桌面 UI（Fluent Theme） |
| **MVVM 模式** | **CommunityToolkit.Mvvm** | 基于 `[ObservableProperty]`、`[RelayCommand]` 的整洁架构 |
| **静态分析引擎** | **Mono.Cecil 0.11.6** | 无需运行游戏的 PE 程序集元数据分析 |
| **单元测试** | **xUnit + Avalonia.Headless** | 非无头单元测试与 UI 无头会话测试（105 个测试） |

---

## 🚀 构建与运行方法

### 前提条件
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 或更高版本

### 1. 克隆仓库
```bash
git clone https://github.com/magjangin/bcl-tool-app.git
cd bcl-tool-app
```

### 2. 构建项目
```powershell
dotnet build BclToolApp.sln -c Release
```

### 3. 运行测试（105 个测试全部通过）
```powershell
dotnet test BclToolApp.sln -p:UsedAvaloniaProducts= -v:minimal
```

### 4. 运行应用程序
```powershell
dotnet run --project BclToolApp.csproj
```
或直接运行构建好的可执行文件：
`bin\Release\net8.0\BclToolApp.exe`

---

## 📖 文档（Documentation）

详细的架构说明和模组制作指南请参阅 [`docs-zh-CN/`](docs-zh-CN/) 文件夹：
- [01. 工具概述与架构](docs-zh-CN/01-tool-overview-and-architecture.md)
- [02. MelonLoader BCL 裁剪指南](docs-zh-CN/02-melonloader-bcl-stripping-guide.md)
- [03. 崩溃诊断与模式分析](docs-zh-CN/03-crash-diagnosis-and-patterns.md)
- [04. 安全备份与完整性管理](docs-zh-CN/04-safety-backup-and-integrity.md)
- [05. 已知问题与改进路线图](docs-zh-CN/05-known-issues-and-improvements.md)
- [813 款已安装 Unity 游戏的裁剪检查结果](STRIPPING_RESULTS.zh-CN.md)

---

## ⚠️ 注意事项

1. **仅分析 Mono**：本工具的 BCL 检查面向 Unity **Mono** 运行时的游戏。IL2CPP 环境会预先编译为 C++，因此仅复制托管 DLL 无法修复 AOT 裁剪。
2. **即使是自动找到的供体，最终也需要人工确认**：[自动查找供体]（`도너 자동 찾기`）会按 Unity LTS 系列、补丁差距和 mscorlib 完整性筛选候选，但不会验证引擎二进制文件是否真正兼容（即使在同一系列中，`mono-2.0-bdwgc.dll` 的大小也会相差数 MB）。自动应用后也请确认候选的依据，并保留移植前的备份。判断标准和实测案例见 [02. 裁剪指南](docs-zh-CN/02-melonloader-bcl-stripping-guide.md#4-供体-bcl-选择技巧与注意事项)。
3. **替换 mscorlib 需谨慎**：`mscorlib.dll` 与运行时引擎（Mono）紧密耦合，使用引擎不匹配的供体可能导致游戏无法启动。不过，模组加载器崩溃的原因大多在 mscorlib，因此只替换附属 DLL 往往无法解决问题。
