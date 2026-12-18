[한국어](../docs/02-melonloader-bcl-stripping-guide.md) · [English](../docs-en/02-melonloader-bcl-stripping-guide.md) · [日本語](../docs-ja/02-melonloader-bcl-stripping-guide.md) · [简体中文](../docs-zh-CN/02-melonloader-bcl-stripping-guide.md)

> This is a translation of the Korean document.

# 02. MelonLoader BCL Stripping Guide

## 1. Background of Unity Managed Code Stripping
To optimize build size and reduce distribution footprint, the Unity engine applies **Managed Code Stripping** by default.
* At build time, BCL classes, methods, and properties not directly referenced by game code (`Assembly-CSharp.dll`) are completely removed from `mscorlib.dll`, `System.Core.dll`, etc.
* This causes zero issues for a pure vanilla game, but it becomes a **critical problem in MelonLoader environments that inject external mods at runtime**.

---

## 2. Stripping Issues from MelonLoader's Perspective

MelonLoader injects itself at game launch and exhibits the following distinct failure modes:

1. **Reflection Deficiencies During Bootstrap**
   - In real-world cases, the symptom hits reflection rather than LINQ first: `Module.GetPEKind` and virtual methods on `System.Reflection.TypeInfo` unused by the game are stripped out of `mscorlib`.
   - MelonLoader: `System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed` (identical on 0.6.6 / 0.7.3). Occurs because the runtime cannot construct the VTable for a type inheriting `TypeInfo`. In Neon Abyss's stripped original `mscorlib`, only 3 out of 17 public methods remained on `TypeInfo`.
   - BepInEx 6: `System.MissingMethodException: void System.Reflection.Module.GetPEKind(...)`.
   - In both cases, the root cause lies in `mscorlib`, so replacing only secondary DLLs like `System.Core.dll` will not fix it.

2. **Custom Mod & HarmonyX Runtime Errors**
   - Rhythm-game custom chart loaders (BMS parsers, audio streaming) and modding tools rely heavily on generic collections, XML/JSON parsers, and regular expressions.
   - In a BCL environment stripped down to only what the game uses, `MissingMethodException` or `TypeLoadException` triggers the moment a mod runs.

---

## 3. 17 Sample API Detection Method (`BclStrippingDetectorService`)

Rather than scanning the entire API surface, this tool checks **17 sample API signatures** offline. The first 3 are actual mod-loader failure points, and the remaining 14 are common BCL APIs.

| Assembly | Target Type & Method | Purpose |
|---|---|---|
| `mscorlib` | `System.Reflection.Module.GetPEKind(PortableExecutableKinds&, ImageFileMachine&)` | BepInEx 6 preloader failure point |
| `mscorlib` | `System.Reflection.TypeInfo.GetDeclaredMethod(String)` | MelonLoader VTable setup failure point (.NET 4.x only) |
| `mscorlib` | `System.Reflection.TypeInfo.get_DeclaredMethods()` | Same as above (.NET 4.x only) |
| `mscorlib` | `System.Activator.CreateInstance(Type)` | Dynamic instantiation check |
| `mscorlib` | `System.Type.GetMethod(String)` | Reflection method lookup check |
| `mscorlib` | `System.Reflection.Assembly.GetTypes()` | Mod assembly discovery |
| `mscorlib` | `System.AppDomain.GetAssemblies()` | AppDomain assembly enumeration |
| `mscorlib` | `System.Reflection.Emit.DynamicMethod.GetILGenerator()` | Essential API for runtime hooks/patches (Harmony) |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode)` | Dynamic IL emission check |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode, MethodInfo)` | Dynamic IL emission (overload) check |
| `mscorlib` | ``System.Collections.Generic.List`1.Add(!0)`` | Basic generic collection operation |
| `System.Core` | `System.Linq.Enumerable.Select` | LINQ projection (generic arity 2) |
| `System.Core` | `System.Linq.Enumerable.Where` | LINQ conditional filter (generic arity 1) |
| `System.Core` | `System.Linq.Enumerable.ToList` | LINQ collection conversion |
| `System.Core` | `System.Linq.Enumerable.Any` | LINQ element predicate |
| `System.Core` | `System.Linq.Expressions.Expression.Constant` | Expression tree construction |
| `System.Core` | ``System.Linq.Expressions.Expression`1.Compile()`` | Dynamic expression compilation |

* **`TypeInfo` samples apply only to `mscorlib` 4.x.** `TypeInfo` was introduced in .NET 4.5 and does not exist in `mscorlib` 2.x (.NET 2.0/3.5 profile). On 2.x, these two are skipped and only 15 samples are counted.
* **Why these samples were added (2026-09-24 scan):** The previous 14 APIs were often used by games themselves and survived stripping. Out of 565 installed `mscorlib` 4.x games, 26 lacked `GetPEKind`, and 15 of those 26 had falsely "passed" the old 14-sample check. All 111 `mscorlib` 2.x games had `GetPEKind`, causing zero false positives from the new samples. See [STRIPPING_RESULTS.en.md](../STRIPPING_RESULTS.en.md) for detailed results.
* Because this is a sample check, passing does not guarantee full integrity.

---

## 4. Donor BCL Selection Tips & Precautions

When choosing a healthy BCL ("Donor") to transplant into a stripped game, follow these principles:

> **[🔎 Auto Find Donor]** in the `[BCL Assembly Comparison]` tab (and "Set Target + Auto Find Donor" in `[Stripping Game Detection]`) automatically applies criteria 1)–2) below to rank candidates (`DonorSearchService`). Only candidates from the same LTS line auto-populate the path; candidates from other lines or with unreadable Unity versions are only listed. Engine compatibility itself cannot be verified automatically, so steps 3)–4) and the final decision still belong to the user. "Set as Donor for Comparison" still simply assigns the selected game's `Managed` folder as-is.

### 1) Closest Patch Version on the Same Unity LTS Line
* Check the Unity version via `UnityPlayer.dll` file properties in the game folder (Properties → Details → Product version).
* **Mono 2.0 / 3.5 profile games**: Older Unity builds (e.g., Unity 5, 2017) use `mscorlib 2.0.0.0`, so you must use a matching Mono 2.0/3.5 Donor. (Bringing `.NET 4.6+` assemblies will prevent runtime boot.)
* **Mono 4.x games (Unity 2018+)**: Based on `mscorlib 4.0.0.0`. Pick the game with the closest patch version within the same LTS line (e.g., `2018.4.x`, `2019.4.x`). Profile folders under a matching Unity Editor's `Editor/Data/MonoBleedingEdge/lib/mono/` (e.g., `unityjit`, naming varies by version) can also serve as candidates, though no empirical success case has been verified with that approach yet.
* **Identical `mono-2.0-bdwgc.dll` file size does NOT mean identical engine.** In both successful transplant cases, the engine file sizes matched exactly while the binaries differed:

| Target Game | Donor | Engine File Size | Actual Difference |
|---|---|---|---|
| Zombie Rollerz (Unity 2019.4.27) | Deadly Days (2019.4.26) | 4,971,912 (identical) | ~1.5 MB different |
| Neon Abyss (Unity 2018.4.21) | One Step From Eden (2018.4.15) | 4,946,376 (identical) | ~3.5 MB different |

  PE files are padded to alignment boundaries, so different versions can have identical byte sizes. Transplants likely succeeded because the ABI between the Mono runtime and BCL stayed compatible within the same LTS line. Conversely, restricting to identical engine hashes would leave Zombie Rollerz with 0 donors.

### 2) Verify the Donor's `mscorlib` Is Intact
* First check whether `Module.GetPEKind` is present. If missing, the donor is also stripped.
* **Having `GetPEKind` does not guarantee completeness.** Mask of Mists—which shares the exact same engine binary as Neon Abyss—has a `mscorlib` (3,901,440 bytes) that contains `GetPEKind` yet has 926 fewer methods than One Step From Eden's `mscorlib` (4,069,888 bytes), indicating a lightly stripped build. Among multiple candidates, choose the **`mscorlib` with the largest file size and highest method count**.
* For this reason, auto-search prioritizes **completeness ahead of patch distance**: candidates in the same line whose method count is below 99% of the maximum are ranked lower with the reason displayed. In a 2026-09-30 real scan (671 installed Mono games), the #1 rank for Neon Abyss (2018.4.21) was Deep Sky Derelicts (2018.4.20, 26,114 methods) rather than same-version Mask of Mists (25,180 methods), which dropped to the bottom. For Zombie Rollerz (2019.4.27), the proven donor Deadly Days (2019.4.26) ranked in the top 2 (tied in `mscorlib` bytes and method count with #1 Boyfriend Dungeon 2019.4.28).

### 3) Compare the Entire `Managed` Folder Including `mscorlib`
* Because most mod-loader crashes originate in `mscorlib` (see Section 2), replacing `mscorlib` is central. Replacing only `System.Core.dll` will not solve it and can cause new errors when an intact `System.Core` looks for stripped APIs in `mscorlib`.
* Likewise, **`mscorlib` must only come from an engine-compatible donor**. It underpins runtime ABI primitives (`System.Object`, `System.String`, etc.), so a mismatch can stop the game from launching.
* Don't stop at the core 6 (`mscorlib`, `System`, `System.Core`, `System.Xml`, `System.Configuration`, `Mono.Security`); compare the entire `Managed` folder by file size against the donor. Neon Abyss even had `System.Data`, `System.Xml.Linq`, and `System.Numerics` stripped, requiring 9 replacements.
  **[Auto-Select Recommended BCL]** automates this comparison: it checks only **BCL-named assemblies where the donor file is larger**. On a real test (`Saga of Yurina`, Unity 6000.3.14f1 → donor `Cozy Marbles`), it automatically picked 9 files: `mscorlib` (2,729,472→4,632,064), `System`, `System.Core`, `System.Xml`, `System.Configuration`, `System.Numerics`, `System.Runtime.Serialization`, `System.Net.Http`, and `Mono.Security`.
* Never copy a donor game's `Assembly-CSharp.dll`, `UnityEngine.*.dll`, or game-specific plugins. Checking those files is now blocked in the UI, and NuGet packages bundled by the donor (`System.Memory.dll`, `System.Text.Json.dll`, etc.) are not treated as BCL either.
* **Core BCLs completely absent from the game** (e.g., `netstandard`, `System.Data`, `System.IO.Compression`, `System.Xml.Linq` in the case above) are listed for visibility without being auto-checked. Only check them manually if a mod crashes looking for that assembly.

### 4) Never Use Reference Assemblies
* DLLs inside Visual Studio SDK folders (e.g., `C:\Program Files (x86)\Reference Assemblies\...`) contain compile-time metadata only, with empty method bodies (no IL).
* Copying them into a game folder causes immediate runtime crashes; always source BCLs from **actual runtime binaries (e.g., shipped Unity game builds)**.
