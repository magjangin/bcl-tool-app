[한국어](STRIPPING_RESULTS.md) · [English](STRIPPING_RESULTS.en.md) · [日本語](STRIPPING_RESULTS.ja.md) · [简体中文](STRIPPING_RESULTS.zh-CN.md)

> このドキュメントは韓国語版の翻訳です。

# インストール済みゲーム BCL ストリッピング検査結果

2026-09-24、`H:\steam` 読み取り検査。Unity 候補 813 本を約 77 秒で検査した。ディスクキャッシュやハードウェアによって所要時間は異なる。

- ストリッピング疑い 26 件 / BCL ファイル欠損 1 件 / 標本 API 通過 607 件 / 判定保留 37 件 / 対象外 142 件
- 17 個の標本 API の型およびメソッドシグネチャを検査した。`TypeInfo` 標本 2 個は .NET 4.5 以降の API のため mscorlib 2.x では検査しない。欠損自体は実際に確認したが、削除原因が必ずストリッピングであるという確定判定ではない。
- 実際のゲームファイルは変更・実行していない。

## 前回検査（2026-09-09、標本 14 個）との違い

前回の 14 標本（`List.Add`、LINQ、`Activator` 等）はゲーム側もよく使う API だったため、ストリッピングを生き残るケースが多かった。Mod ローダーが実際に失敗する箇所である `Module.GetPEKind`（BepInEx 6 の `MissingMethodException`）と `TypeInfo` 仮想メソッド（MelonLoader の `VTable setup of type System.Reflection.DelegatingTypeInfo failed`）を標本に追加した。

- 現在インストールされている mscorlib 4.x ゲーム 565 本のうち `GetPEKind` がないゲームは 26 本で、下記の疑い一覧と完全に一致する。このうち 15 本は前回の 14 標本だけでは「通過」だった。
- mscorlib 2.x ゲーム 111 本はすべて `GetPEKind` を持っており、新標本による誤検知はない。
- すでに移植を終えたゲームの `.dll.orig` 原本を別途検査した結果: Neon Abyss 3/17、Zombie Rollerz 5/17、In Falsus Demo 3/17 で、いずれも疑い判定となった。前回の標本では Neon Abyss と In Falsus Demo は「通過」だった。アプリは `.orig` ファイルを読まないため、この検査はアプリ外で同じ検知器を用いて実施した。

## ストリッピング疑いゲーム

「ローダー失敗箇所」は `Module.GetPEKind`、`TypeInfo.GetDeclaredMethod`、`TypeInfo.get_DeclaredMethods` のうち欠損しているものを示す。

| ゲーム | 欠損標本 API | ローダー失敗箇所 | その他の欠損 |
|---|---:|---|---|
| Röki | 7/17 | 3 個すべて | `DynamicMethod.GetILGenerator`, `Enumerable.ToList`, `Expression`, ``Expression`1`` |
| Geometry Arena | 6/17 | 3 個すべて | `DynamicMethod.GetILGenerator`, `Expression`, ``Expression`1`` |
| Do You even Forklift | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| GRIME | 5/17 | 3 個すべて | `Expression.Constant`, ``Expression`1.Compile`` |
| Insurmountable | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| Lovux | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| MiniMetro | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| Quadrata | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| Slingbot Survivors | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| Voxelgram | 5/17 | 3 個すべて | `Expression`, ``Expression`1`` |
| Citizens | 4/17 | 3 個すべて | `DynamicMethod.GetILGenerator` |
| Bridge Constructor Portal | 3/17 | 3 個すべて | - |
| Chef Knight | 3/17 | 3 個すべて | - |
| Dorfromantik | 3/17 | 3 個すべて | - |
| Hell Clock | 3/17 | 3 個すべて | - |
| MateEngine | 3/17 | 3 個すべて | - |
| Meow's Meow | 3/17 | 3 個すべて | - |
| MOUSE | 3/17 | 3 個すべて | - |
| NEEDY GIRL OVERDOSE | 3/17 | 3 個すべて | - |
| Saga of Yurina | 3/17 | 3 個すべて | - |
| Skul | 3/17 | 3 個すべて | - |
| The Past Within | 3/17 | 3 個すべて | - |
| Vectronom | 3/17 | 3 個すべて | - |
| X Invader | 3/17 | 3 個すべて | - |
| 子産み島 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |
| NejiSimTma03 | 2/17 | `GetPEKind`, `TypeInfo.GetDeclaredMethod` | - |

## その他

In Falsus Demo は「BCL ファイル欠損」に分類された。実際にはデモ削除後に残ったフォルダであり、実行ファイルと `UnityPlayer.dll` は存在しない。`if-app_Data/Managed` には `.dll.orig` 原本 7 個と `System.Drawing.dll` のみ、ゲームフォルダには MelonLoader 関連ファイルのみが残っている。ゲーム探索が `*_Data` フォルダがあるだけでゲームと認識するためである（[既知の問題](docs/05-known-issues-and-improvements.ja.md)）。

Neon Abyss と Zombie Rollerz の**現在の DLL は 17 個の標本 API をすべて通過**する。すでに移植済みの状態であるためである。

判定保留には System.Core 2.0.5.0 のようなサポート対象外プロファイルが含まれる。標本検査であるため、それ以外の API が削除されていたりメソッド本体のみが変形されたケースは見逃す可能性がある。

全ファイル別の根拠: [JSON 結果](stripping-scan-results.json)
