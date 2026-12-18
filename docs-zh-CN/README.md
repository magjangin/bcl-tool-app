[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> 本文档为韩语原版的翻译。

# BCL Porting & Mod Crash Assistant 技术文档 (Documentation)

**BCL Porting & Mod Crash Assistant** 是一款专用工具，用于检测在基于 Unity（Mono / IL2CPP）的游戏中应用 MelonLoader 等模组加载器及自定义模组时发生的**托管代码裁剪（Managed Code Stripping）与 BCL（Base Class Library）缺失**问题，并安全地移植（Transplant）和恢复程序集。

---

## 📚 文档目录 (Table of Contents)

1. [**01. 工具概述与架构 (Tool Overview & Architecture)**](./01-tool-overview-and-architecture.md)
   - 应用结构与技术栈（.NET 8、Avalonia UI、Mono.Cecil）
   - 4 大核心模块（检测、诊断、比较、移植）详细设计
2. [**02. MelonLoader BCL 裁剪指南 (MelonLoader BCL Stripping Guide)**](./02-melonloader-bcl-stripping-guide.md)
   - Unity Managed Code Stripping 原理
   - MelonLoader 引导及模组加载时的 BCL 缺失机制
   - 供体 BCL 选择标准与安全移植实战工作流
3. [**03. 崩溃日志诊断模式 (Crash Diagnosis & Patterns)**](./03-crash-diagnosis-and-patterns.md)
   - `MissingMethodException`、`TypeLoadException`、`FileNotFoundException` 判定标准
   - 区分 BCL 缺失与游戏自身代码（`Assembly-CSharp`）裁剪的方法
   - MelonLoader 最新日志模式与原生崩溃处理
4. [**04. 安全备份与完整性校验 (Safety, Backup & Integrity)**](./04-safety-backup-and-integrity.md)
   - `.bcl-backup.json` 清单结构
   - SHA-256 哈希校验与磁盘链接（Junction/Symlink）防护
   - 移植失败时的自动回滚与原状恢复机制
5. [**05. 已知问题与改进路线图 (Known Issues & Roadmap)**](./05-known-issues-and-improvements.md)
   - 已解决的复现测试与 2026-09-24 检查中发现的遗留问题
   - 异步 I/O 迁移、FolderPicker UI、多备份管理器等改进路线图

---

## ⚡ 快速开始 (Quick Start)

### 构建与测试
```powershell
# 运行单元测试（含防止 Avalonia 产品统计异常的选项）
dotnet test BclToolApp.sln --no-restore -p:UsedAvaloniaProducts= -v:minimal

# 运行发布版构建
dotnet run --project BclToolApp.csproj -c Release
```

### 默认推荐工作流
```mermaid
flowchart LR
    A[1. 检测被裁剪游戏] --> B[Steam 自动搜索及 17 个样本 API 静态检查]
    B --> C{疑似裁剪?}
    C -->|Yes| D[指定为目标游戏]
    C -->|No / 手动确认| E[崩溃日志诊断]
    E --> F[2. 程序集比较]
    D --> F
    F --> G[自动准备: 解析路径 → 查找供体 → 比较 → 勾选推荐 BCL]
    G --> H[3. 执行安全移植]
    H --> I[创建自动备份 -> SHA-256 校验移植]
```
