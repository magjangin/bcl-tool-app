[한국어](STRIPPING_RESULTS.md) · [English](STRIPPING_RESULTS.en.md) · [日本語](STRIPPING_RESULTS.ja.md) · [简体中文](STRIPPING_RESULTS.zh-CN.md)

> 本文档为韩语原版的翻译。

# 已安装游戏 BCL 裁剪检查结果

2026-09-24，对 `H:\steam` 进行只读检查。约 77 秒内检查了 813 个 Unity 候选项（耗时随磁盘缓存与硬件不同而变化）。

- 疑似裁剪 26 个 / BCL 文件缺失 1 个 / 样本 API 通过 607 个 / 暂缓判定 37 个 / 不在范围内 142 个
- 检查了 17 个样本 API 的类型与方法签名。其中 2 个 `TypeInfo` 样本为 .NET 4.5 及以上 API，在 mscorlib 2.x 中不予检查。虽已确认存在缺失，但并非确定所有移除原因均源于裁剪。
- 未修改或运行任何实际游戏文件。

## 与上次检查（2026-09-09，14 个样本）的差异

先前的 14 个样本（`List.Add`、LINQ、`Activator` 等）多为游戏自身也常用的 API，往往能在裁剪中幸存。本次将模组加载器实际崩溃的位置——`Module.GetPEKind`（BepInEx 6 的 `MissingMethodException`）与 `TypeInfo` 虚方法（MelonLoader 的 `VTable setup of type System.Reflection.DelegatingTypeInfo failed`）加入了样本。

- 当前已安装的 565 款 mscorlib 4.x 游戏中，缺少 `GetPEKind` 的游戏共 26 款，与下方疑似列表完全一致。其中有 15 款在先前的 14 样本检查中曾显示“通过”。
- 111 款 mscorlib 2.x 游戏全部包含 `GetPEKind`，新样本未造成任何误报。
- 单独检查已完成移植游戏的 `.dll.orig` 原文件结果：Neon Abyss 3/17、Zombie Rollerz 5/17、In Falsus Demo 3/17，全部被判为疑似裁剪。按旧样本检查时，Neon Abyss 与 In Falsus Demo 曾显示“通过”。由于应用本身不读取 `.orig` 文件，此项检查是在应用外使用同一检测器完成的。

## 疑似裁剪的游戏

“加载器失败点”指 `Module.GetPEKind`、`TypeInfo.GetDeclaredMethod`、`TypeInfo.get_DeclaredMethods` 中缺失的项。

| 游戏 | 缺失样本 API | 加载器失败点 | 其他缺失 |
|---|---:|---|---|
| Röki | 7/17 | 全部 3 个 | `DynamicMethod.GetILGenerator`, `Enumerable.ToList`, `Expression`, ``Expression`1`` |
| Geometry Arena | 6/17 | 全部 3 个 | `DynamicMethod.GetILGenerator`, `Expression`, ``Expression`1`` |
| Do You even Forklift | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| GRIME | 5/17 | 全部 3 个 | `Expression.Constant`, ``Expression`1.Compile`` |
| Insurmountable | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| Lovux | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| MiniMetro | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| Quadrata | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| Slingbot Survivors | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| Voxelgram | 5/17 | 全部 3 个 | `Expression`, ``Expression`1`` |
| Citizens | 4/17 | 全部 3 个 | `DynamicMethod.GetILGenerator` |
| Bridge Constructor Portal | 3/17 | 全部 3 个 | - |
| Chef Knight | 3/17 | 全部 3 个 | - |
| Dorfromantik | 3/17 | 全部 3 个 | - |
| Hell Clock | 3/17 | 全部 3 个 | - |
| MateEngine | 3/17 | 全部 3 个 | - |
| Meow's Meow | 3/17 | 全部 3 个 | - |
| MOUSE | 3/17 | 全部 3 个 | - |
| NEEDY GIRL OVERDOSE | 3/17 | 全部 3 个 | - |
| Saga of Yurina | 3/17 | 全部 3 个 | - |
| Skul | 3/17 | 全部 3 个 | - |
| The Past Within | 3/17 | 全部 3 个 | - |
| Vectronom | 3/17 | 全部 3 个 | - |
| X Invader | 3/17 | 全部 3 个 | - |
| 子産み島 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |
| NejiSimTma03 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |

## 其他

In Falsus Demo 被归类为“BCL 文件缺失”。实际上它是 Demo 卸载后残留的目录，里面已无可执行文件与 `UnityPlayer.dll`。`if-app_Data/Managed` 中仅剩 7 个 `.dll.orig` 原文件与 `System.Drawing.dll`，游戏目录中也仅剩 MelonLoader 相关文件。这是因为游戏扫描只要看到 `*_Data` 目录就会将其识别为游戏（见[已知问题](docs/05-known-issues-and-improvements.zh-CN.md)）。

Neon Abyss 与 Zombie Rollerz **当前的 DLL 可通过全部 17 个样本 API**，因为它们已是完成移植的状态。

暂缓判定中包含 System.Core 2.0.5.0 等不在支持范围内的配置文件。由于属于抽样检查，其他 API 被删除或仅方法体被修改的情况可能会漏检。

全部按文件划分的依据：[JSON 结果](stripping-scan-results.json)
