[한국어](../docs/05-known-issues-and-improvements.md) · [English](../docs-en/05-known-issues-and-improvements.md) · [日本語](../docs-ja/05-known-issues-and-improvements.md) · [简体中文](../docs-zh-CN/05-known-issues-and-improvements.md)

> 本文档为韩语原版的翻译。

# 05. 已知问题与改进路线图 (Known Issues & Roadmap)

## 1. 已解决的复现测试（19 项）

`BclToolApp.Tests/BugReproTests.cs` 中收录了从真实 Steam 库与模组环境中收集的边界案例与回归测试，已全部修复并通过。全部测试共 114 个，全部通过（2026-11-27 v1.3.0，新增内部异常链解析/双向符号对照/属性与字段符号检查等 3 项，实现 0 编译警告）。

| 编号 | 测试名称 | 原有现象 | 解决方式 |
|:---:|---|---|---|
| **1** | `MonoTypeLoadTokenFormatForStrippedBclTypeIsTransplantCandidate` | 漏解析 Mono 特有的 token 格式（`with token 01000015 from typeref`） | 在 `TypeLoadRegex` 中新增 `typeref` token 模式 |
| **2** | `ApiMissingFromGameProfileIsNotTreatedAsStripping` | .NET 2.0 游戏（Cuphead 等）请求 .NET 4.6+ 专用 API（`Array.Empty`）时误判为 BCL 裁剪 | 若游戏 `mscorlib` 版本低于 4 则判为配置文件不支持（目前仅判定 `Array.Empty`） |
| **3** | `BepInEx5FatalLineIsLoaderBootstrap` | 未识别 BepInEx 5 特有的日志头（`[Fatal  :   BepInEx]`） | 在 `LoaderBootstrapRegex` 中新增 `\[Fatal\s*:\s*BepInEx\]` 模式 |
| **4** | `MissingNuGetPackageShippedByModIsNotTransplantCandidate` | 将应由模组自行随包附带的 NuGet 库（`System.Runtime.CompilerServices.Unsafe` 等）误判为 BCL 缺失 | 将 NuGet 专用程序集列表与 Version 5~9 程序集排除在移植候选之外（见下文第 3 章第 13 条） |
| **5** | `Il2cppEngineIcallIsNotLabelledGameCodeByNameGuess` | `VideoPlayer::set_url` 等引擎 icall 因包含“Player”一词而误判为 `GameCodeStripping` | 将 `in the il2cpp runtime` 语句归为原生问题，并把 `VideoPlayer`、`UnityEngine`、`::` 等排除出游戏代码判定 |
| **6** | `ReferenceAssemblyDonorIsRejected` | 将仅含编译期元数据的 Reference Assembly 指定为供体时被放行 | 只要存在 `ReferenceAssemblyAttribute` 就在写入前中止整个移植 |
| **7** | `RestoreDoesNotRevertFilesChangedAfterTransplant` | 移植完成后因 Steam 更新等原因变更的文件会被旧备份无条件覆盖 | 在清单中记录 `ReplacedFiles` 并仅恢复这些文件（仅新增文件的移植见下文第 3 章第 7 条） |
| **8** | `RollbackAfterUnbackedSecondTransplantDoesNotLeaveMixedState` | 无备份进行第 2 次移植后再从旧备份恢复时，仅部分文件回滚导致状态混合 | 若移植时未创建备份，则禁用更早备份的恢复按钮 |
| **9** | `JunctionedGameFolderIsNotSilentlyDropped` | 通过 Junction（符号链接）挂载的游戏目录在无警告情况下从扫描列表中丢失 | 跳过同时记录到警告列表 |
| **10** | `PlayerLogIsFoundInLocalLow` | 未查找位于游戏目录之外 `%USERPROFILE%\AppData\LocalLow` 路径下的 `Player.log` | 通过 `*_Data/app.info` 的公司名/产品名关联 LocalLow 日志 |
| **11** | `ReadOnlyFileTransplantAndRestoreCanSucceed` | 复制或删除带有 Steam 完整性或只读属性的目标文件时抛出 `UnauthorizedAccessException` 崩溃 | 写入/删除目标文件前通过 `EnsureWritable` / `SafeDelete` 自动解除 ReadOnly 属性 |
| **12** | `AsyncViewModelScanningAndTransplantWork` | 大容量程序集比较与移植操作时 UI 卡死及缺少异步状态 | 接入 `ScanAsync`、`ExecuteTransplantAsync`、`RestoreLastBackupAsync` 与状态绑定 |
| **13** | `InvalidFieldTypeExceptionIsDiagnosedCorrectly` | 未分类 Mono 运行时实例字段类型解析失败（`TypeLoadException: Invalid type ... for instance field ...`） | 新增 `InvalidFieldTypeRegex` 并准确区分 BCL 与游戏代码类型 |
| **14** | `ManualOrigBackupIsDetected` | 无法感知过去手动备份的 `.dll.orig` 文件存在，难以判断游戏是否已移植 | 在检测与比较服务中实时探测 `.orig` 是否存在并显示徽章/备注 |
| **15** | `FindBackupsReturnsValidEntries` | 重启应用后无法查看历史备份时间点列表并选择恢复 | 实现扫描上级目录 `.bcl-backup.json` 的 `FindBackups` 与按时间点选择恢复 |
| **16** | `IncludeMissingCriticalBclSelectionWorks` | 游戏中完全缺失的核心 BCL（`System.Core.dll` 等）未纳入推荐选择 | 通过 `IncludeMissingCriticalBcl` 选项支持一键勾选目标游戏中缺失的核心 BCL |
| **17** | `InnerExceptionInOneLineCrashLogIsExtractedAndDiagnosed` | 未能从单行包装异常（`TypeInitializationException ---> MissingMethodException`）中提取根因 BCL 缺失 | 在 `TryMatchCrashLine` 中优先提取 `--->` 内部异常并扩展正则表达式 |
| **18** | `SideBySideSymbolComparisonDetectsStrippingDifference` | 仅检查游戏程序集，无法对照供体中是否实际存在该符号 | 通过 `CompareMemberBetweenAssemblies` 两侧同时检查并诊断裁剪是否可解 |
| **19** | `SymbolSearchInspectsPropertiesAndFields` | 符号搜索仅对照方法，无法检查属性/字段/事件的裁剪情况 | 全面对照 `type.Properties`、`type.Fields`、`type.Events` 并规范化 `::` |

---

## 2. 2026-09-24 检查中修复的问题

| 领域 | 原有现象 | 修复 |
|---|---|---|
| 裁剪检测器 | 14 个样本多为游戏也会使用的 API，因此在裁剪中幸存，将实际模组加载器崩溃的游戏判为“通过”。在已安装游戏中漏掉了 26 款缺失 `GetPEKind` 游戏里的 15 款，连已移植的 Neon Abyss 与 In Falsus Demo 原文件（`.orig`）也判为“通过” | 新增 `Module.GetPEKind`、`TypeInfo.GetDeclaredMethod`、`TypeInfo.get_DeclaredMethods` 样本（共 17 个）。`TypeInfo` 仅适用于 `mscorlib` 4.x。重新扫描结果漏检 0 款、新增误报 0 款（[STRIPPING_RESULTS.zh-CN.md](../STRIPPING_RESULTS.zh-CN.md)） |
| 日志分析器 | 将 MelonLoader 的真实崩溃 `TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed` 判为“未知 / 非移植目标” | 新增 `VTable setup of type ... failed` 模式。若为 `System.*` 类型则归为移植候选，并引导用户在检测标签页确认 `GetPEKind` 与 `TypeInfo`；第三方类型暂缓判定 |

---

## 3. 2026-09-30 自动化改造中修复的问题

在排查实际使用（`Saga of Yurina`, Unity 6000.3.14f1）时“填入游戏目录却没有任何反应”的过程中一并修复了以下项目：

| 领域 | 原有现象 | 修复 |
|---|---|---|
| 路径输入 | 粘贴游戏安装目录后毫无反应，因为输入框当时只接受 `..._Data\Managed` | `GameDiscoveryService.ResolveBclDirectory` 会将游戏目录、`*_Data`、`Managed`、可执行文件与带引号路径统一解析为 `Managed` 目录；遇到 IL2CPP 或多个 Managed 候选时会显示原因 |
| 比较标签页 | “全选缺失 DLL 进行移植”会把供体游戏的第三方 DLL（如 `ZLinq.dll`）也选上，而被裁剪的文件却因“内容差异”未被选中 | 新增基于 `IsRecommended`（供体侧更大的 BCL）的 **[自动选择推荐 BCL]**；缺失切换仅作用于 BCL 名称 |
| 比较·移植 | 勾选供体的 `Assembly-CSharp.dll`、`UnityEngine.*.dll` 也能移植 | 当命中 `BclAssemblyCatalog.IsGameOrEngineCode` 时 `CanTransplant` 为 false |
| 比较标签页 | 未显示文件大小导致无法肉眼判断裁剪情况，且 BCL 被淹没在供体游戏数百个 DLL 中 | 显示大小变化（`2,729,472B → 4,632,064B`）、默认开启“仅显示 BCL 程序集”、优先排序推荐与核心 BCL |
| 分类 | 核心 BCL 列表缺少 `Mono.Security.dll`、`System.Configuration.dll`、`System.Xml.Linq.dll`，且把 `System.Memory.dll` 等 NuGet 包当作 BCL | 通过 `BclAssemblyCatalog` 集中管理分类并改为白名单制（排除 NuGet 与游戏代码） |

---

## 4. 2026-11-20 改进与瓶颈排查中修复的问题

| 领域 | 原有现象 | 修复 |
|---|---|---|
| 恢复安全性 | 恢复仅添加文件的移植（`ReplacedFiles` 为空、仅有 `AddedFiles`）时会覆盖全部 `Files`，把移植后因 Steam 更新变更的游戏代码也回退 | 只要 `AddedFiles` 或 `ReplacedFiles` 任一非空，即判定为移植备份：仅移除新增的 DLL 并仅恢复被替换的文件（`BclTransplantService.RestoreBackup`） |
| 日志分析 (.NET 10+) | `Version=[5-9]\.` 正则无法过滤 `Version=10.0.0.0` 及以上版本 | 扩展为 `Version=(?:[5-9]\|[1-9]\d+)\.` 以排除全部 .NET 5+（`CrashLogAnalyzerService.HasBclEvidence`） |
| 日志分析优先级 | 靠前的无害/暂缓判定异常（`FileLoadException` 等）掩盖了靠后的真实 BCL 缺失（`MissingMethodException`、`VTableSetup`） | 对所有匹配候选应用优先级（BCL 缺失 > 游戏/ABI/原生 > 引导 > 暂缓判定）以选出决定性原因（`CrashLogAnalyzerService.Analyze`） |
| 游戏扫描 | 仅剩 `*_Data` 空目录的已卸载游戏残留文件夹被列为“BCL 文件缺失” | 若 `Managed`、IL2CPP 元数据、`UnityPlayer.dll`、`*.exe` 全都不存在，则视为残留目录并排除（`GameDiscoveryService.InspectGame`） |
| UI 文案 | 标题写着“Unity / IL2CPP 模组加载器 BCL 裁剪诊断”，与仅支持 Mono 的范围不符 | 更正为“Unity Mono 模组加载器 BCL 裁剪诊断与安全移植助手”（`Views/MainWindow.axaml`） |
| 性能：日志尾部读取 | `ReadLogTail` 从头读到尾且每块都裁剪前端，产生 O(N²) 瓶颈 | 支持 `stream.CanSeek` 时改为从文件末尾回退 `maxCharacters * 4 + 4096` 字节并对齐 UTF-8 字符边界的 O(maxCharacters) 方式（`GameDiscoveryService.ReadLogTail`） |
| 性能：目录比较 | `CompareDirectories` 串行执行 + `ReadingMode.Immediate` + 大小不同的文件也计算 SHA-256 | 改为 `ReadingMode.Deferred`、大小不匹配时跳过 SHA-256、采用 `Parallel.For` 并行分析（`BclAssemblyInspectorService`） |
| 性能：海量游戏扫描 | `GameDiscoveryViewModel.DiscoverAsync` 在单线程中顺序检查批次内游戏 | 通过线程安全的 `BclStrippingDetectorService` 配合 `Parallel.For`（最多 8 线程）并行执行（`GameDiscoveryViewModel.DiscoverAsync`） |
| 构建质量 | `BugReproTests.cs` 中的 `xUnit1031` 同步阻塞警告 | 整理为 `async Task` + `await session.Dispatch(...)`，实现 0 构建警告 |

---

## 5. 待确认（遗留的已知问题·尚未修复）

| 编号 | 领域 | 问题 | 位置 |
|:---:|---|---|---|
| **1** | 供体选择 | 自动找供体仅检查 `mscorlib`。即使供体的 `System.Core.dll` 等其余 BCL 被裁剪仍会进入候选，且不验证引擎（`mono-2.0-bdwgc.dll`）兼容性（仅以同一 LTS 系列为依据）。“指定为对比供体”按钮依然不做任何检查直接传入路径 | `DonorSearchService`, `GameDiscoveryViewModel.UseAsDonor` |
| **2** | 自动选择 | 推荐依据为“供体侧文件更大”。大小相等或更小但特定 API 被裁剪的情况会漏判。游戏中缺失的核心 BCL 仅在列表提示而不自动勾选 | `BclAssemblyInspectorService.CompareDirectories` |
| **3** | 检测·比较 | 不读取手动移植留下的 `.dll.orig` 原文件，因此无法在应用内查看已移植游戏的原始状态 | `BclStrippingDetectorService`, `BclAssemblyInspectorService` |
| **4** | 诊断范围 | 不诊断随游戏打包的第三方 DLL（如 `ZString.dll`）被裁剪的情况。检测器只看 `mscorlib`·`System.Core`，日志分析器对非 `System.*` 的 VTable 错误暂缓判定。暂不识别 `Invalid type ... for instance field` 格式 | `BclStrippingDetectorService`, `CrashLogAnalyzerService` |
| **5** | 重构候选 | `CrashLogAnalyzerService.IsGameSpecificMember` 采用 `game`·`player`·`stage` 等子串启发式判断，存在误分类可能。`ClassifyCrash` 分支也较长，可按异常种类拆分为独立处理函数。由于会改变行为，请先补充回归测试再推进 | `CrashLogAnalyzerService` |
| **6** | 备份开销 | 移植备份会复制 `Managed` 顶层全部文件并重读计算哈希。若仅复制被替换的 DLL 可降低开销，但会改变通用快照恢复语义，故暂缓 | `BclTransplantService.CreateBackup` |

### 性能改进记录（2026-11-23 审计及 2026-11-26 v1.1.0）
* `GameDiscoveryService.Discover`：并行执行游戏目录检查（`InspectGame`，最多 8 线程）。路径收集与去重保持串行，结果按名称排序、警告排序以保持输出顺序稳定。
* `DonorSearchService.Find`：并行将前 30 个候选的 `mscorlib` 精细分析填充到缓存后再按排名顺序判定，结果与此前完全一致。
* `GameDiscoveryService.InspectGame` 的 `app.info` 读取将空 `catch` 收缩为 IO/权限错误。
* `BclTransplantService`：通过 `EnsureWritable` 与 `SafeDelete` 从根源上防止因文件 ReadOnly 属性引起的写入/删除失败，增强对 Steam 更新的耐受性。
* `AssemblyDiffViewModel` & `TransplantViewModel`：新增 `ScanAsync()`、`ExecuteTransplantAsync()`、`RestoreLastBackupAsync()` 并提供 `IsScanning`、`IsTransplanting` 状态绑定，避免大容量目录比较及移植操作时 UI 卡死。

---

## 6. 后续架构与 UI/UX 改进路线图

### 🔎 自动查找供体（已实现 · `DonorSearchService`）
* 收集同一 Unity LTS 系列中补丁接近的游戏与 Unity 编辑器 Mono 配置文件作为候选，优先推荐 `Module.GetPEKind` 完好且 `mscorlib` 方法数最多的项。`mono-2.0-bdwgc.dll` 大小一致并不代表引擎相同，故不作为依据。
* Unity 版本依次从 `UnityPlayer.dll` 版本资源 → `*_Data/globalgamemanagers` 内嵌字符串读取。不同 LTS 系列或无法确认版本的候选不会自动填入路径。
* 遗留任务：按大小对比所选供体与目标的 `Managed` 目录，**直接给出待替换文件列表建议**（目前仅确定供体目录，文件选择仍在比较标签页手动完成）。

### 🚀 异步 I/O 迁移（解决 UI 卡死）
* 将 `AssemblyDiffViewModel.ScanCommand` 与 `TransplantViewModel.ExecuteTransplantCommand` 从 `[RelayCommand]` 迁移至 `AsyncRelayCommand`（`Task.Run`）。
* 接入进度条（`ProgressBar`）与取消令牌（`CancellationToken`），确保处理文件数众多的游戏时 UI 不会陷入无响应。

### 📁 引入目录选择对话框 (`FolderPicker`)
* 绑定 Avalonia 的 `TopLevel.GetTopLevel(this).StorageProvider.OpenFolderPickerAsync()`，消除手动输入路径的繁琐操作。
* 保存最近使用的供体 BCL 路径与游戏路径收藏/历史记录（History）。

### 🛡️ 多备份管理器 (Backup History Manager)
* 目前仅在应用内存中保留最后一次备份路径。计划扫描上级目录中的 `.bcl-backup.json` 文件，以表格形式可视化展示备份创建时间、复制文件数与目标路径。
* 提供可选择任意历史时间点备份进行回滚的快照恢复 UI。
