[한국어](../docs/02-melonloader-bcl-stripping-guide.md) · [English](../docs-en/02-melonloader-bcl-stripping-guide.md) · [日本語](../docs-ja/02-melonloader-bcl-stripping-guide.md) · [简体中文](../docs-zh-CN/02-melonloader-bcl-stripping-guide.md)

> このドキュメントは韓国語版の翻訳です。

# 02. MelonLoader BCL ストリッピングガイド (MelonLoader BCL Stripping Guide)

## 1. Unity Managed Code Stripping の背景
Unity エンジンはビルド容量を最適化し配布サイズを削減するため、**マネージドコードストリッピング（Managed Code Stripping）**技術を標準で適用しています。
* ビルド時にゲームコード（`Assembly-CSharp.dll`）が直接参照しない BCL クラス、メソッド、プロパティを `mscorlib.dll` や `System.Core.dll` などから完全に削除します。
* 純正のバニラゲーム単体では何の問題もなく動作しますが、**実行時に外部 Mod を注入する MelonLoader 環境では致命的な問題**となります。

---

## 2. MelonLoader 視点でのストリッピング問題点

MelonLoader はゲーム起動時に注入（Injection）されて動作するため、次のような特有の現象が発生します:

1. **ブートストラップ段階でのリフレクション欠損**
   - 実際に確認された症状は LINQ よりもリフレクション側です。ゲームが使わない `Module.GetPEKind` と `System.Reflection.TypeInfo` の仮想メソッドが `mscorlib` から削り取られます。
   - MelonLoader: `System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed`（0.6.6 / 0.7.3 共通）。`TypeInfo` を継承した型の VTable を構築できずに発生します。ストリッピングされた Neon Abyss 原版 `mscorlib` の `TypeInfo` には、public メソッドが 17 個中 3 個しか残っていませんでした。
   - BepInEx 6: `System.MissingMethodException: void System.Reflection.Module.GetPEKind(...)`。
   - いずれも原因が `mscorlib` にあるため、`System.Core.dll` のような付属 DLL だけを差し替えても解決しません。

2. **カスタム Mod および HarmonyX のランタイムエラー**
   - リズムゲームのカスタム譜面ローダー（BMS パーサー、オーディオストリーミング）やモディングツールは、広範なジェネリックコレクション、XML/JSON パーサー、正規表現を使用します。
   - ゲームに必要なメソッドだけが残された BCL 環境では、Mod が動作した瞬間に `MissingMethodException` や `TypeLoadException` が発生します。

---

## 3. 17 標本 API 検出方式 (`BclStrippingDetectorService`)

本ツールは全 API 一覧ではなく**標本 API シグネチャ 17 個**をオフラインで検査します。先頭の 3 個は Mod ローダーが実際に失敗する箇所、残りの 14 個は一般的な BCL API です。

| アセンブリ | 検査対象の型およびメソッド | 目的 |
|---|---|---|
| `mscorlib` | `System.Reflection.Module.GetPEKind(PortableExecutableKinds&, ImageFileMachine&)` | BepInEx 6 プリローダー失敗箇所 |
| `mscorlib` | `System.Reflection.TypeInfo.GetDeclaredMethod(String)` | MelonLoader VTable setup 失敗箇所 (.NET 4.x 専用) |
| `mscorlib` | `System.Reflection.TypeInfo.get_DeclaredMethods()` | 同上 (.NET 4.x 専用) |
| `mscorlib` | `System.Activator.CreateInstance(Type)` | 動的インスタンス生成検査 |
| `mscorlib` | `System.Type.GetMethod(String)` | リフレクションメソッド探索検査 |
| `mscorlib` | `System.Reflection.Assembly.GetTypes()` | Mod アセンブリ探索用 |
| `mscorlib` | `System.AppDomain.GetAssemblies()` | ドメインアセンブリ照会用 |
| `mscorlib` | `System.Reflection.Emit.DynamicMethod.GetILGenerator()` | ランタイムフック/パッチ (Harmony) 必須 API |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode)` | 動的 IL 出力検査 |
| `mscorlib` | `System.Reflection.Emit.ILGenerator.Emit(OpCode, MethodInfo)` | 動的 IL 出力（オーバーロード）検査 |
| `mscorlib` | ``System.Collections.Generic.List`1.Add(!0)`` | ジェネリックコレクション基本演算 |
| `System.Core` | `System.Linq.Enumerable.Select` | LINQ プロジェクション (ジェネリックアリティ 2) |
| `System.Core` | `System.Linq.Enumerable.Where` | LINQ 条件フィルタ (ジェネリックアリティ 1) |
| `System.Core` | `System.Linq.Enumerable.ToList` | LINQ コレクション変換 |
| `System.Core` | `System.Linq.Enumerable.Any` | LINQ 要素検査 |
| `System.Core` | `System.Linq.Expressions.Expression.Constant` | 式木 (Expression Tree) 構築 |
| `System.Core` | ``System.Linq.Expressions.Expression`1.Compile()`` | 動的式コンパイル |

* **`TypeInfo` 標本は mscorlib 4.x にのみ適用します。** `TypeInfo` は .NET 4.5 で追加された API のため、mscorlib 2.x（.NET 2.0/3.5 プロファイル）には元々存在しません。2.x ではこの 2 つをスキップし 15 個のみを数えます。
* **標本を追加した理由（2026-09-24 実測）:** 従来の 14 個はゲーム側もよく使う API だったためストリッピングで生き残るケースが多くありました。インストール済み mscorlib 4.x ゲーム 565 本のうち `GetPEKind` がない 26 本中 15 本を、従来の 14 標本は「通過」と判定していました。mscorlib 2.x ゲーム 111 本はすべて `GetPEKind` を持っており、新標本による誤検知はありませんでした。詳しい結果は [STRIPPING_RESULTS.ja.md](../STRIPPING_RESULTS.ja.md) にあります。
* 標本検査であるため、通過が全体の整合性を保証するわけではありません。

---

## 4. Donor BCL 選定のコツと注意事項

ストリッピングされたゲームへ移植する正常な BCL（"Donor"）を選ぶ際は、以下の原則を守る必要があります。

> `[BCL アセンブリ比較]` タブの **[🔎 ドナー自動検索]**（および `[ストリッピングゲーム検知]` タブの「対象指定 + ドナー自動検索」）が下記 1)〜2) の基準を自動適用して候補順位を作成します（`DonorSearchService`）。同じ LTS 系列の候補のみパスへ自動入力し、別系列や Unity バージョンを読めなかった候補は一覧表示のみを行います。エンジン互換性自体は検証できないため、3)〜4) と最終判断は引き続き人の役割です。「比較用 Donor に指定」は従来通り選択したゲームの `Managed` フォルダをそのまま指定します。

### 1) 同じ Unity LTS 系列の近いパッチバージョン
* Unity バージョンはゲームフォルダ内の `UnityPlayer.dll` ファイルバージョン（プロパティ → 詳細 → 製品バージョン）で確認します。
* **Mono 2.0 / 3.5 プロファイルゲーム**: 旧世代 Unity（例: Unity 5, 2017 等）の場合は `mscorlib 2.0.0.0` ベースなので、同じ Mono 2.0/3.5 Donor を使う必要があります。（.NET 4.6+ アセンブリを持ち込むとランタイム起動不可）
* **Mono 4.x ゲーム（Unity 2018+）**: `mscorlib 4.0.0.0` ベースです。同じ LTS 系列（例: `2018.4.x`、`2019.4.x`）でパッチバージョンが最も近いゲームを選びます。同バージョンの Unity Editor の `Editor/Data/MonoBleedingEdge/lib/mono/` 配下のプロファイルフォルダ（例: `unityjit`、バージョンにより名称異なる）も候補になり得ますが、この方式での成功実測事例はまだありません。
* **`mono-2.0-bdwgc.dll` のサイズが同じでも同じエンジンとは限りません。** 成功事例 2 件はいずれもエンジンファイルサイズは同一でしたが、バイナリは異なっていました:

| 対象ゲーム | ドナー | エンジンファイルサイズ | 実際の差分 |
|---|---|---|---|
| Zombie Rollerz (Unity 2019.4.27) | Deadly Days (2019.4.26) | 4,971,912 同一 | 約 150 万バイト異なる |
| Neon Abyss (Unity 2018.4.21) | One Step From Eden (2018.4.15) | 4,946,376 同一 | 約 350 万バイト異なる |

  PE ファイルはアライメント単位でサイズが揃えられるため、別バージョンでもサイズが一致することがあります。移植が成功した理由は、同じ LTS 系列内で Mono ランタイムと BCL 間のインターフェースが維持されていたためと考えられます。逆にエンジンハッシュまで一致するゲームだけを探すと、Zombie Rollerz はドナーが 0 個になります。

### 2) ドナー `mscorlib` が完全であるか確認
* まず `Module.GetPEKind` があるか確認します。なければドナーもストリッピングされています。
* **`GetPEKind` があっても完全である保証はありません。** Neon Abyss とエンジンバイナリが完全に一致する Mask of Mists の `mscorlib`（3,901,440 バイト）は `GetPEKind` を持ちながらも、One Step From Eden の `mscorlib`（4,069,888 バイト）よりメソッド数が 926 個少ないです。弱めにストリッピングされたビルドと考えられます。候補が複数ある場合は **ファイルサイズが最も大きく、メソッド数が最も多い `mscorlib`** を選びます。
* そのため自動探索では**完全性をパッチ距離より優先**します: 同じ系列候補のうちメソッド数が最大値の 99% に満たないものは順位を下げて理由を表示します。2026-09-30 実測（インストール済み Mono ゲーム 671 本）では、Neon Abyss（2018.4.21）の 1 位は同バージョンの Mask of Mists ではなく Deep Sky Derelicts（2018.4.20、26,114 個）となり、Mask of Mists（25,180 個）は最下位へ下がりました。Zombie Rollerz（2019.4.27）では実際に成功したドナー Deadly Days（2019.4.26）が上位 2 件に入りました（1 位 Boyfriend Dungeon 2019.4.28 は `mscorlib` のバイト数・メソッド数が Deadly Days と同一）。

### 3) `mscorlib` を含め `Managed` フォルダ全体を比較
* Mod ローダークラッシュの原因は大半が `mscorlib` にあるため（第 2 章参照）、`mscorlib` の差し替えが核となります。`System.Core.dll` だけを替えても解決せず、完全な `System.Core` が削られた `mscorlib` の API を見つけられず別のエラーが出る場合もあります。
* それだけに **`mscorlib` はエンジンと合うドナーからのみ** 持ってくる必要があります。`System.Object` や `System.String` などランタイム ABI の根幹であるため、エンジンが合わないとゲームが起動しないことがあります。
* 基本 6 種（`mscorlib`, `System`, `System.Core`, `System.Xml`, `System.Configuration`, `Mono.Security`）だけを見て終わらず、`Managed` フォルダ全体をドナーとファイルサイズで比較します。Neon Abyss は `System.Data`、`System.Xml.Linq`、`System.Numerics` まで削られており 9 個を差し替えました。
  **[推奨 BCL 自動選択]** がこの比較を代行します: **BCL 名であり、かつドナー側のファイルの方が大きいもの** だけをチェックします。実測（`Saga of Yurina`, Unity 6000.3.14f1 → ドナー `Cozy Marbles`）では `mscorlib`（2,729,472→4,632,064）、`System`、`System.Core`、`System.Xml`、`System.Configuration`、`System.Numerics`、`System.Runtime.Serialization`、`System.Net.Http`、`Mono.Security` の 9 個が自動で捕捉されました。
* ドナーゲームの `Assembly-CSharp.dll`、`UnityEngine.*.dll`、ゲーム専用プラグインは絶対に持ち込まないでください。現在これらのファイルはチェック自体がブロックされており、ドナーゲームが同梱した NuGet パッケージ（`System.Memory.dll`, `System.Text.Json.dll` 等）も BCL として扱いません。
* **ゲームに一切存在しない主要 BCL**（上記ケースの `netstandard`, `System.Data`, `System.IO.Compression`, `System.Xml.Linq`）は自動選択せず一覧に通知するだけにします。Mod がそのアセンブリを探してクラッシュする場合にのみ手動でチェックしてください。

### 4) 参照アセンブリ (Reference Assembly) 絶対禁止
* Visual Studio SDK フォルダ（例: `C:\Program Files (x86)\Reference Assemblies\...`）の DLL にはコンパイル時用のメタデータのみが入っており、実際のメソッド本体（IL コード）が空です。
* これをゲームフォルダへコピーすると実行時に即クラッシュするため、必ず **実際のランタイム実行バイナリ（Unity 配布物など）** から取得してください。
