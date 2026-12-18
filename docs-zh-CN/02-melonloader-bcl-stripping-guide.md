[한국어](../docs/02-melonloader-bcl-stripping-guide.md) · [English](../docs-en/02-melonloader-bcl-stripping-guide.md) · [日本語](../docs-ja/02-melonloader-bcl-stripping-guide.md) · [简体中文](../docs-zh-CN/02-melonloader-bcl-stripping-guide.md)

> 本文档为韩语原版的翻译。

# 02. MelonLoader BCL 裁剪指南 (MelonLoader BCL Stripping Guide)

## 1. Unity Managed Code Stripping 的背景
Unity 引擎为优化构建体积并缩减分发大小，默认启用了**托管代码裁剪（Managed Code Stripping）**技术。
* 在构建阶段，将游戏代码（`Assembly-CSharp.dll`）未直接引用的 BCL 类、方法与属性从 `mscorlib.dll`、`System.Core.dll` 等程序集中彻底删除。
* 对于纯原版游戏而言运行毫无问题，但在**运行时注入外部模组的 MelonLoader 环境下则会成为致命问题**。

---

## 2. 从 MelonLoader 视角看裁剪问题

MelonLoader 在游戏启动时注入并运行，具有以下固有特性与故障表现：

1. **引导阶段的反射缺失**
   - 实际确认的症状往往先出现在反射而非 LINQ 上。游戏未使用的 `Module.GetPEKind` 与 `System.Reflection.TypeInfo` 虚方法会从 `mscorlib` 中被裁掉。
   - MelonLoader：`System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed`（0.6.6 / 0.7.3 相同）。由于无法为继承 `TypeInfo` 的类型构建 VTable 而触发。在被裁剪的 Neon Abyss 原版 `mscorlib` 中，`TypeInfo` 的 17 个 public 方法仅剩 3 个。
   - BepInEx 6：`System.MissingMethodException: void System.Reflection.Module.GetPEKind(...)`。
   - 两种情况根因都在 `mscorlib`，仅替换 `System.Core.dll` 等附属 DLL 无法解决。

2. **自定义模组与 HarmonyX 运行时错误**
   - 音游自定义谱面加载器（BMS 解析器、音频流处理）及模组工具广泛使用泛型集合、XML/JSON 解析器与正则表达式。
   - 在仅保留游戏所需方法的 BCL 环境下，模组一旦运行就会立即抛出 `MissingMethodException` 或 `TypeLoadException`。

---

## 3. 17 个样本 API 检测方式 (`BclStrippingDetectorService`)

本工具不会扫描全量 API 列表，而是在离线状态下检查 **17 个样本 API 签名**。前 3 个是模组加载器实际失败的位置，其余 14 个是常见 BCL API。

| 程序集 | 检查目标类型与方法 | 用途 |
|---|---|---|
| `mscorlib` | `System.Reflection.Module.GetPEKind(PortableExecutableKinds&, ImageFileMachine&)` | BepInEx 6 预加载器失败点 |
| `mscorlib` | `System.Reflection.TypeInfo.GetDeclaredMethod(String)` | MelonLoader VTable setup 失败点（仅 .NET 4.x） |
| `mscorlib` | `System.Reflection.TypeInfo.get_DeclaredMethods()` | 同上（仅 .NET 4.x） |
| `mscorlib` | `System.Activator.CreateInstance(Type)` | 动态实例化检查 |
| `mscorlib` | `System.Type.GetMethod(String)` | 反射方法查找检查 |
| `mscorlib` | `System.Reflection.Assembly.GetTypes()` | 用于模组程序集扫描 |
| `mscorlib` | `System.AppDomain.GetAssemblies()` | 用于域内程序集查询 |
| `mscorlib` | `System.Reflection.Emit.DynamicMethod.GetILGenerator()` | 运行时钩子/补丁 (Harmony) 必备 API |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode)` | 动态 IL 生成检查 |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode, MethodInfo)` | 动态 IL 生成（重载）检查 |
| `mscorlib` | ``System.Collections.Generic.List`1.Add(!0)`` | 泛型集合基础操作 |
| `System.Core` | `System.Linq.Enumerable.Select` | LINQ 投影（泛型元数 2） |
| `System.Core` | `System.Linq.Enumerable.Where` | LINQ 条件过滤（泛型元数 1） |
| `System.Core` | `System.Linq.Enumerable.ToList` | LINQ 集合转换 |
| `System.Core` | `System.Linq.Enumerable.Any` | LINQ 元素检查 |
| `System.Core` | `System.Linq.Expressions.Expression.Constant` | 表达式树（Expression Tree）构建 |
| `System.Core` | ``System.Linq.Expressions.Expression`1.Compile()`` | 动态表达式编译 |

* **`TypeInfo` 样本仅适用于 `mscorlib` 4.x。** `TypeInfo` 是 .NET 4.5 新增的 API，在 `mscorlib` 2.x（.NET 2.0/3.5 配置文件）中原本就不存在。2.x 会跳过这两项，仅统计 15 个。
* **新增样本的原因（2026-09-24 实测）：** 原有的 14 个多为游戏自身也常用的 API，往往能从裁剪中幸存。在已安装的 565 款 `mscorlib` 4.x 游戏中，缺少 `GetPEKind` 的 26 款游戏里有 15 款被旧的 14 样本判为“通过”。111 款 `mscorlib` 2.x 游戏全部拥有 `GetPEKind`，新样本未产生任何误报。详细结果见 [STRIPPING_RESULTS.zh-CN.md](../STRIPPING_RESULTS.zh-CN.md)。
* 由于属于抽样检查，通过并不代表整体完整性无缺。

---

## 4. 供体 BCL 选择技巧与注意事项

为被裁剪的游戏选择用于移植的正常 BCL（“Donor”/供体）时，应遵守以下原则：

> `[BCL 程序集比较]` 标签页中的 **[🔎 自动查找供体]**（以及 `[裁剪游戏检测]` 标签页的“指定目标 + 自动查找供体”）会自动套用下方 1)~2) 标准生成候选排名（`DonorSearchService`）。仅同 LTS 系列的候选会自动填入路径，其他系列或无法读取 Unity 版本的候选仅在列表中展示。工具本身无法验证引擎兼容性，因此 3)~4) 与最终判断仍需人工把关。“指定为对比供体”仍如以往一样直接填入所选游戏的 `Managed` 目录。

### 1) 同一 Unity LTS 系列中最接近的补丁版本
* Unity 版本通过游戏目录中 `UnityPlayer.dll` 的文件版本（属性 → 详细信息 → 产品版本）确认。
* **Mono 2.0 / 3.5 配置文件游戏**：旧版 Unity（如 Unity 5、2017 等）基于 `mscorlib 2.0.0.0`，因此必须使用同为 Mono 2.0/3.5 的供体。（引入 `.NET 4.6+` 程序集会导致运行时无法启动。）
* **Mono 4.x 游戏（Unity 2018+）**：基于 `mscorlib 4.0.0.0`。在同一 LTS 系列（如 `2018.4.x`、`2019.4.x`）中选择补丁版本最接近的游戏。同版本 Unity Editor 的 `Editor/Data/MonoBleedingEdge/lib/mono/` 下属配置文件目录（如 `unityjit`，名称随版本不同而异）也可作为候选，但目前尚无以此方式成功的实测案例。
* **`mono-2.0-bdwgc.dll` 大小相同并不代表引擎完全一致。** 两起成功案例中引擎文件大小虽一致，但二进制内容并不相同：

| 目标游戏 | 供体 | 引擎文件大小 | 实际差异 |
|---|---|---|---|
| Zombie Rollerz (Unity 2019.4.27) | Deadly Days (2019.4.26) | 4,971,912 相同 | 相差约 150 万字节 |
| Neon Abyss (Unity 2018.4.21) | One Step From Eden (2018.4.15) | 4,946,376 相同 | 相差约 350 万字节 |

  由于 PE 文件按对齐单位填充大小，不同版本也可能出现字节数完全一致的情况。移植成功的原因推测在于同一 LTS 系列内 Mono 运行时与 BCL 之间的接口保持了兼容。反之，若强求连引擎哈希也完全一致，Zombie Rollerz 的供体数量将变为 0。

### 2) 确认供体 `mscorlib` 是否完整
* 首先查看是否存在 `Module.GetPEKind`。若没有，说明供体本身也被裁剪过。
* **即使有 `GetPEKind` 也不能保证完整。** 与 Neon Abyss 引擎二进制完全相同的 Mask of Mists，其 `mscorlib`（3,901,440 字节）虽然带有 `GetPEKind`，却比 One Step From Eden 的 `mscorlib`（4,069,888 字节）少了 926 个方法，属于轻度裁剪构建。当候选较多时，应选择**文件体积最大且方法数最多的 `mscorlib`**。
* 因此自动查找会**将完整性排在补丁距离之前**：同系列候选中若方法数未达到最大值的 99%，就会降低排名并显示原因。在 2026-09-30 实测（671 款已安装 Mono 游戏）中，Neon Abyss（2018.4.21）的第一顺位并非同版本的 Mask of Mists，而是 Deep Sky Derelicts（2018.4.20，26,114 个），Mask of Mists（25,180 个）则排到末尾。Zombie Rollerz（2019.4.27）实际成功的供体 Deadly Days（2019.4.26）位列前 2（第一顺位 Boyfriend Dungeon 2019.4.28 的 `mscorlib` 字节数与方法数均与 Deadly Days 相同）。

### 3) 连同 `mscorlib` 在内比较整个 `Managed` 目录
* 模组加载器崩溃的原因大多在 `mscorlib`（参见第 2 章），因此替换 `mscorlib` 才是关键。只替换 `System.Core.dll` 无法解决问题，甚至可能因完整的 `System.Core` 找不到被裁掉的 `mscorlib` API 而引发其他报错。
* 正因如此，**`mscorlib` 只能取自与引擎匹配的供体**。它是 `System.Object`、`System.String` 等运行时 ABI 的根基，一旦引擎不匹配，游戏可能根本无法启动。
* 不要只看基础 6 件套（`mscorlib`、`System`、`System.Core`、`System.Xml`、`System.Configuration`、`Mono.Security`），而应将整个 `Managed` 目录与供体按文件大小对比。Neon Abyss 就连 `System.Data`、`System.Xml.Linq`、`System.Numerics` 也被裁剪，共替换了 9 个文件。
  **[自动选择推荐 BCL]** 会代为完成这一对比：仅勾选**属于 BCL 名称且供体侧文件更大的项目**。实测（`Saga of Yurina`，Unity 6000.3.14f1 → 供体 `Cozy Marbles`）中自动选中了 `mscorlib`（2,729,472→4,632,064）、`System`、`System.Core`、`System.Xml`、`System.Configuration`、`System.Numerics`、`System.Runtime.Serialization`、`System.Net.Http`、`Mono.Security` 共 9 个文件。
* 绝对不要带入供体游戏的 `Assembly-CSharp.dll`、`UnityEngine.*.dll` 或游戏专用插件。目前这些文件在界面中已被禁止勾选，供体游戏自带的 NuGet 包（`System.Memory.dll`、`System.Text.Json.dll` 等）也不会被当作 BCL。
* **游戏中完全缺失的核心 BCL**（如上例中的 `netstandard`、`System.Data`、`System.IO.Compression`、`System.Xml.Linq`）不会自动勾选，仅在列表中提示。仅当模组因找不到该程序集而崩溃时再手动勾选。

### 4) 严禁使用引用程序集 (Reference Assembly)
* Visual Studio SDK 目录（如 `C:\Program Files (x86)\Reference Assemblies\...`）中的 DLL 仅包含编译期元数据，实际方法体（IL 代码）为空。
* 将其复制到游戏目录会导致运行时立即崩溃，因此务必从**真实的运行时可执行二进制文件（如 Unity 发布版等）**中获取。
