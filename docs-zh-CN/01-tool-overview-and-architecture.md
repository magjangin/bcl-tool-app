[한국어](../docs/01-tool-overview-and-architecture.md) · [English](../docs-en/01-tool-overview-and-architecture.md) · [日本語](../docs-ja/01-tool-overview-and-architecture.md) · [简体中文](../docs-zh-CN/01-tool-overview-and-architecture.md)

> 本文档为韩语原版的翻译。

# 01. 工具概述与架构 (Tool Overview & Architecture)

## 1. 概述
**BCL Porting & Mod Crash Assistant** 是一款专用工具，用于在离线状态下安全诊断并修复因 Unity 游戏模组制作时常见的 BCL 裁剪而导致的模组加载器引导失败及运行时崩溃。

- **核心理念**：
  - 不直接执行游戏二进制文件，仅通过**纯静态分析（`Mono.Cecil`）**检测风险因素。
  - 修改文件时始终以 **SHA-256 哈希完整性校验**与**自动备份/自动回滚**为基本原则。

---

## 2. 技术栈与库

| 组件 | 技术栈 | 说明 |
|---|---|---|
| **运行时框架** | **.NET 8 (LTS)** | 高性能文件 I/O 与现代 C# 语言特性 |
| **UI 框架** | **Avalonia UI 12** | 跨平台 XAML 桌面 UI、响应式渲染 |
| **MVVM 模式** | **CommunityToolkit.Mvvm** | 基于 `[ObservableProperty]`、`[RelayCommand]` 的整洁架构 |
| **静态分析引擎** | **Mono.Cecil 0.11.6** | 无需运行游戏即可分析 PE 程序集元数据、类型与方法签名 |
| **测试框架** | **xUnit + Avalonia.Headless** | 支持无界面单元测试与 UI 无头会话测试 |

---

## 3. 解决方案与项目结构

```text
bcl tool app/
├── Assets/                          # UI 资源（图标等）
├── Models/                          # 数据模型层
│   ├── AssemblyDiffItem.cs          # 程序集比较结果项
│   ├── BclStrippingResult.cs        # 裁剪检查结果及状态枚举
│   ├── CrashDiagnosisResult.cs      # 日志诊断结果及崩溃分类
│   ├── DonorCandidate.cs            # 供体候选排名及 BCL 配置文件（Unity·mscorlib）
│   └── InstalledGame.cs             # 扫描到的游戏实例信息
├── Services/                        # 业务逻辑与核心引擎
│   ├── BclAssemblyCatalog.cs           # 分类 BCL / 游戏·引擎代码 / NuGet 包名
│   ├── BclAssemblyInspectorService.cs  # 双方目录程序集比较及移植推荐判定
│   ├── BclStrippingDetectorService.cs  # 基于 17 个样本 API 的 BCL 裁剪静态检测
│   ├── BclTransplantService.cs         # 创建备份、SHA-256 校验移植及回滚/恢复
│   ├── CrashLogAnalyzerService.cs      # MelonLoader/Player.log 正则诊断引擎
│   ├── DonorSearchService.cs           # 基于 Unity LTS 系列与 mscorlib 完整性的自动找供体
│   └── GameDiscoveryService.cs         # 自动扫描 Steam 库与 Unity 游戏
├── ViewModels/                      # MVVM 视图模型层
│   ├── AssemblyDiffViewModel.cs     # 程序集比较标签页 VM
│   ├── GameDiscoveryViewModel.cs    # 裁剪游戏自动检测标签页 VM
│   ├── LogAnalyzerViewModel.cs      # 崩溃日志诊断标签页 VM
│   ├── MainWindowViewModel.cs       # 标签页导航与总控 VM
│   ├── TransplantViewModel.cs       # 安全移植与恢复标签页 VM
│   └── ViewModelBase.cs             # 基础 VM 基类
├── Views/                           # Avalonia XAML 视图层
│   ├── MainWindow.axaml             # 主窗口 UI 定义（4 大标签页）
│   └── MainWindow.axaml.cs          # 主窗口后台代码
├── BclToolApp.Tests/                # 单元测试项目 (xUnit)
│   ├── BclStrippingDetectorTests.cs # 裁剪检测引擎验证
│   ├── BugReproTests.cs             # 真实环境复现 Bug 回归测试
│   ├── DiagnosticRegressionTests.cs # 日志诊断器回归测试
│   ├── DonorSearchTests.cs          # 自动找供体排名与排除规则测试
│   ├── GameDiscoveryTests.cs        # Steam 库扫描测试
│   ├── PortingTests.cs              # 移植/备份/恢复·回滚测试
│   └── UnitTest1.cs                 # 日志诊断器基础分类测试
└── docs/                            # 技术文档
```

---

## 4. 4 大核心模块交互流程

```mermaid
sequenceDiagram
    autonumber
    actor User as 用户 (Hwayoungwang)
    participant GD as GameDiscovery (检测)
    participant Det as StrippingDetector (检查)
    participant Log as LogAnalyzer (日志诊断)
    participant Diff as AssemblyDiff (比较)
    participant Trans as Transplant (移植)

    User->>GD: 请求扫描 Steam 库
    GD->>Det: 静态检查已发现游戏的 Managed BCL (17 个样本 API)
    Det-->>GD: 判定为疑似裁剪 (Suspected) / 通过
    GD-->>User: 优先显示疑似游戏列表

    opt 若存在崩溃日志
        User->>Log: 输入 MelonLoader/Latest.log
        Log-->>User: 诊断 BCL API 缺失并给出目标程序集
    end

    User->>Diff: 指定目标游戏（自动查找并排序供体，也可手动输入）
    Diff-->>User: 显示缺失 DLL 列表 (MissingInGame) 及版本对比
    
    User->>Trans: 执行安全移植 (ExecuteTransplant)
    Trans->>Trans: 1) 对原 Managed 目录进行 SHA-256 备份 (.bcl-backup.json)
    Trans->>Trans: 2) 将 Donor DLL 载入内存校验后复制
    Trans->>Trans: 3) 字节完整性比对（失败时立即自动回滚）
    Trans-->>User: 移植完成并输出日志
```
