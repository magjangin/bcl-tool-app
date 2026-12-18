[한국어](STRIPPING_RESULTS.md) · [English](STRIPPING_RESULTS.en.md) · [日本語](STRIPPING_RESULTS.ja.md) · [简体中文](STRIPPING_RESULTS.zh-CN.md)

> This is a translation of the Korean document.

# Installed Games BCL Stripping Scan Results

2026-09-24, read-only scan of `H:\steam`. Scanned 813 Unity candidates in ~77 seconds (timing varies with disk cache and hardware).

- Suspected stripping: 26 / Missing BCL file: 1 / Passed sample APIs: 607 / Inconclusive: 37 / Out of scope: 142
- Checked type and method signatures of 17 sample APIs. The 2 `TypeInfo` samples are .NET 4.5+ APIs and are skipped on mscorlib 2.x. Missing APIs were confirmed, though removal is not definitively proven to be caused by stripping in every case.
- No actual game files were modified or executed.

## Differences from Previous Scan (2026-09-09, 14 samples)

The previous 14 samples (`List.Add`, LINQ, `Activator`, etc.) were APIs commonly used by games themselves and often survived stripping. Added the actual mod-loader failure points: `Module.GetPEKind` (`MissingMethodException` in BepInEx 6) and `TypeInfo` virtual methods (`VTable setup of type System.Reflection.DelegatingTypeInfo failed` in MelonLoader).

- Among 565 currently installed mscorlib 4.x games, 26 lack `GetPEKind`—matching the suspected list below 1:1. Fifteen of these previously "passed" under the old 14-sample check.
- All 111 mscorlib 2.x games have `GetPEKind`, so the new samples introduced zero false positives.
- Separately scanning the `.dll.orig` backups of already-transplanted games: Neon Abyss 3/17, Zombie Rollerz 5/17, In Falsus Demo 3/17—all flagged as suspected. Under the previous samples, Neon Abyss and In Falsus Demo had "passed". Since the app does not read `.orig` files, this check was run outside the app using the same detector.

## Suspected Stripped Games

"Loader failure points" refers to which of `Module.GetPEKind`, `TypeInfo.GetDeclaredMethod`, and `TypeInfo.get_DeclaredMethods` are missing.

| Game | Missing Sample APIs | Loader Failure Points | Other Missing |
|---|---:|---|---|
| Röki | 7/17 | All 3 | `DynamicMethod.GetILGenerator`, `Enumerable.ToList`, `Expression`, ``Expression`1`` |
| Geometry Arena | 6/17 | All 3 | `DynamicMethod.GetILGenerator`, `Expression`, ``Expression`1`` |
| Do You even Forklift | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| GRIME | 5/17 | All 3 | `Expression.Constant`, ``Expression`1.Compile`` |
| Insurmountable | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| Lovux | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| MiniMetro | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| Quadrata | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| Slingbot Survivors | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| Voxelgram | 5/17 | All 3 | `Expression`, ``Expression`1`` |
| Citizens | 4/17 | All 3 | `DynamicMethod.GetILGenerator` |
| Bridge Constructor Portal | 3/17 | All 3 | - |
| Chef Knight | 3/17 | All 3 | - |
| Dorfromantik | 3/17 | All 3 | - |
| Hell Clock | 3/17 | All 3 | - |
| MateEngine | 3/17 | All 3 | - |
| Meow's Meow | 3/17 | All 3 | - |
| MOUSE | 3/17 | All 3 | - |
| NEEDY GIRL OVERDOSE | 3/17 | All 3 | - |
| Saga of Yurina | 3/17 | All 3 | - |
| Skul | 3/17 | All 3 | - |
| The Past Within | 3/17 | All 3 | - |
| Vectronom | 3/17 | All 3 | - |
| X Invader | 3/17 | All 3 | - |
| 子産み島 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |
| NejiSimTma03 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |

## Other Notes

In Falsus Demo was classified as "Missing BCL file". In reality it is a leftover folder after uninstalling the demo, with no executable and no `UnityPlayer.dll`. `if-app_Data/Managed` only contains 7 `.dll.orig` backups and `System.Drawing.dll`, and the game folder only has MelonLoader files. This happens because game discovery treats any `*_Data` folder as a game ([Known Issues](docs/05-known-issues-and-improvements.en.md)).

The **current DLLs** of Neon Abyss and Zombie Rollerz **pass all 17 sample APIs**, because they have already been transplanted.

"Inconclusive" includes unsupported profiles such as `System.Core` 2.0.5.0. Because this is a sample-based check, games where other APIs were stripped or only method bodies were altered can be missed.

Full per-file evidence: [JSON results](stripping-scan-results.json)
