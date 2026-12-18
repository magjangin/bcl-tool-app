[한국어](../docs/05-known-issues-and-improvements.md) · [English](../docs-en/05-known-issues-and-improvements.md) · [日本語](../docs-ja/05-known-issues-and-improvements.md) · [简体中文](../docs-zh-CN/05-known-issues-and-improvements.md)

> このドキュメントは韓国語版の翻訳です。

# 05. 既知の問題と改善ロードマップ (Known Issues & Roadmap)

## 1. 解決済みの再現テスト (19 件)

`BclToolApp.Tests/BugReproTests.cs` には実際の Steam ライブラリとモディング環境から集めたエッジケースと回帰テストが入っており、すべて解決されて通過しています。全テストは 114 件であり、すべて通過します（2026-11-27 v1.3.0、インナー例外連鎖パース/双方向シンボル照合/プロパティ・フィールドシンボル検査など 3 件追加、警告 0 件達成）。

| 番号 | テスト名称 | 元の現象 | 解決方式 |
|:---:|---|---|---|
| **1** | `MonoTypeLoadTokenFormatForStrippedBclTypeIsTransplantCandidate` | Mono 特有のトークン形式（`with token 01000015 from typeref`）パース漏れ | `TypeLoadRegex` に `typeref` トークンパターンを追加 |
| **2** | `ApiMissingFromGameProfileIsNotTreatedAsStripping` | .NET 2.0 ゲーム（Cuphead 等）で .NET 4.6+ 専用 API（`Array.Empty`）要求時に BCL ストリッピングと誤診 | ゲーム `mscorlib` バージョンが 4 未満ならプロファイル未対応と判定（現在は `Array.Empty` のみ判別） |
| **3** | `BepInEx5FatalLineIsLoaderBootstrap` | BepInEx 5 特有のログヘッダー（`[Fatal  :   BepInEx]`）未認識 | `LoaderBootstrapRegex` に `\[Fatal\s*:\s*BepInEx\]` パターンを追加 |
| **4** | `MissingNuGetPackageShippedByModIsNotTransplantCandidate` | Mod が同梱すべき NuGet ライブラリ（`System.Runtime.CompilerServices.Unsafe` 等）を BCL 欠損と誤診 | NuGet 専用アセンブリ一覧と Version 5〜9 アセンブリは移植候補から除外（下記 3 章 13 番参照） |
| **5** | `Il2cppEngineIcallIsNotLabelledGameCodeByNameGuess` | `VideoPlayer::set_url` のようなエンジン icall に「Player」が含まれ `GameCodeStripping` と誤診 | `in the il2cpp runtime` 文言はネイティブ問題に分類し、`VideoPlayer`・`UnityEngine`・`::` 等はゲームコード判定から除外 |
| **6** | `ReferenceAssemblyDonorIsRejected` | コンパイル用メタデータ専用の Reference Assembly が Donor に指定されたとき通過してしまう | `ReferenceAssemblyAttribute` があれば書き込み前に移植全体を中断 |
| **7** | `RestoreDoesNotRevertFilesChangedAfterTransplant` | 移植完了後に Steam アップデート等で更新されたファイルが古いバックアップで無条件上書きされる | マニフェストに `ReplacedFiles` を記録し、そのファイルのみ復元（ただし追加のみの移植は下記 3 章 7 番参照） |
| **8** | `RollbackAfterUnbackedSecondTransplantDoesNotLeaveMixedState` | バックアップなしで 2 回目の移植を行った後に以前のバックアップへ復元すると一部ファイルのみロールバックされ不完全状態になる | バックアップなしで移植した場合は以前バックアップの復元ボタンを無効化 |
| **9** | `JunctionedGameFolderIsNotSilentlyDropped` | Junction（シンボリックリンク）で接続されたゲームフォルダが警告もなく検索一覧から漏れる | スキップしつつ警告一覧へ記録 |
| **10** | `PlayerLogIsFoundInLocalLow` | ゲームフォルダ外にある `%USERPROFILE%\AppData\LocalLow` パスの `Player.log` 未探索 | `*_Data/app.info` の会社名/製品名で LocalLow ログを連携 |
| **11** | `ReadOnlyFileTransplantAndRestoreCanSucceed` | Steam 整合性や読み取り専用属性が付いた対象ファイルのコピー・削除時に `UnauthorizedAccessException` クラッシュ | 対象ファイルの書き込み/削除前に `EnsureWritable` / `SafeDelete` で ReadOnly 属性を自動解除 |
| **12** | `AsyncViewModelScanningAndTransplantWork` | 大容量アセンブリ比較および移植作業時の UI フリーズおよび非同期状態欠落 | `ScanAsync`、`ExecuteTransplantAsync`、`RestoreLastBackupAsync` および状態バインディングを連携 |
| **13** | `InvalidFieldTypeExceptionIsDiagnosedCorrectly` | Mono ランタイムのインスタンスフィールド型解決失敗（`TypeLoadException: Invalid type ... for instance field ...`）未分類 | `InvalidFieldTypeRegex` 追加および BCL vs ゲームコード型の正確な判別 |
| **14** | `ManualOrigBackupIsDetected` | 過去に手動でバックアップしておいた `.dll.orig` ファイルの有無が分からず移植済みゲームの判別が困難 | 検知および比較サービスで `.orig` 存在有無をリアルタイム探知しバッジ/ノートを表示 |
| **15** | `FindBackupsReturnsValidEntries` | アプリ再起動後に過去作成されたバックアップ時点一覧の確認および選択復元が不可 | 親ディレクトリ内の `.bcl-backup.json` をスキャンする `FindBackups` および時点選択復元を実装 |
| **16** | `IncludeMissingCriticalBclSelectionWorks` | ゲームに全くない主要 BCL（`System.Core.dll` 等）が推奨選択から漏れる | `IncludeMissingCriticalBcl` オプションを通じて対象ゲームに欠損した主要 BCL もワンクリック選択に対応 |
| **17** | `InnerExceptionInOneLineCrashLogIsExtractedAndDiagnosed` | 単一行ラッパー例外（`TypeInitializationException ---> MissingMethodException`）から原因 BCL 欠損を未抽出 | `TryMatchCrashLine` で `--->` インナー例外を優先抽出し正規表現を拡張 |
| **18** | `SideBySideSymbolComparisonDetectsStrippingDifference` | ゲームアセンブリのみ検査してドナーにシンボルが実際存在するか照合不可 | `CompareMemberBetweenAssemblies` で両側同時検査およびストリッピング解決可否を診断 |
| **19** | `SymbolSearchInspectsPropertiesAndFields` | シンボル検索がメソッドのみ照合しプロパティ/フィールド/イベントのストリッピング検査不可 | `type.Properties`、`type.Fields`、`type.Events` 全数照合および `::` 正規化 |

---

## 2. 2026-09-24 点検で修正した内容

| 領域 | 元の現象 | 修正 |
|---|---|---|
| ストリッピング検知器 | 14 標本がゲームも使う API のためストリッピングを生き残り、実際 Mod ローダーが失敗するゲームを「通過」と判定。インストール済みゲームのうち `GetPEKind` がない 26 本中 15 本を見逃し、移植済みの Neon Abyss・In Falsus Demo の原本（`.orig`）も「通過」 | `Module.GetPEKind`、`TypeInfo.GetDeclaredMethod`、`TypeInfo.get_DeclaredMethods` 標本を追加（17 個）。`TypeInfo` は mscorlib 4.x のみに適用。再検査の結果、見逃しゲーム 0 件、新規誤検知 0 件（[STRIPPING_RESULTS.ja.md](../STRIPPING_RESULTS.ja.md)） |
| ログ解析器 | MelonLoader の実クラッシュ `TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed` を「不明 / 移植対象外」と判定 | `VTable setup of type ... failed` パターンを追加。`System.*` 型なら移植候補に分類し、検知タブで `GetPEKind`・`TypeInfo` を確認するよう案内。サードパーティ型は判断保留 |

---

## 3. 2026-09-30 自動化作業で修正した内容

実運用（`Saga of Yurina`, Unity 6000.3.14f1）で「ゲームフォルダを入れたのに何も起きない」問題を追跡しながら併せて修正した項目です。

| 領域 | 元の現象 | 修正 |
|---|---|---|
| パス入力 | ゲームインストールフォルダを貼り付けても無反応だった。フィールドが `..._Data\Managed` のみを受け付けていたため | `GameDiscoveryService.ResolveBclDirectory` がゲームフォルダ・`*_Data`・`Managed`・実行ファイル・引用符付きパスのすべてを `Managed` フォルダへ変換。IL2CPP・Managed 候補多数は理由を表示 |
| 比較タブ | 「全欠損 DLL 移植選択」がドナーゲームのサードパーティ DLL（`ZLinq.dll` 等）まで選び、肝心のストリッピングされたファイルは「内容差分」として選択されなかった | `IsRecommended`（ドナー側の方が大きい BCL）基準の **[推奨 BCL 自動選択]** を追加。欠損トグルは BCL 名のみに適用 |
| 比較・移植 | ドナーの `Assembly-CSharp.dll`、`UnityEngine.*.dll` もチェックすると移植されてしまった | `BclAssemblyCatalog.IsGameOrEngineCode` に該当すると `CanTransplant` が false |
| 比較タブ | ファイルサイズを表示せずストリッピング有無を目視できず、ドナーゲーム DLL 数百個に BCL が埋もれていた | サイズ変化（`2,729,472B → 4,632,064B`）表示、「BCL アセンブリのみ表示」デフォルトオン、推奨・主要 BCL 優先ソート |
| 分類 | 主要 BCL 一覧に `Mono.Security.dll`、`System.Configuration.dll`、`System.Xml.Linq.dll` がなく、`System.Memory.dll` のような NuGet パッケージを BCL 扱いしていた | `BclAssemblyCatalog` で分類を一元化し、許可リスト方式へ変更（NuGet・ゲームコード除外） |

---

## 4. 2026-11-20 改善およびボトルネック解消で修正した内容

| 領域 | 元の現象 | 修正 |
|---|---|---|
| 復元安全性 | ファイル追加のみの移植（`ReplacedFiles` が空で `AddedFiles` のみ）を復元すると `Files` 全体を上書きし、移植後に Steam アップデートで変わったゲームコードまで戻してしまう | `AddedFiles` または `ReplacedFiles` が 1 つでもあれば移植バックアップと判別し、追加された DLL のみ削除して置換ファイルのみ復元（`BclTransplantService.RestoreBackup`） |
| ログ解析 (.NET 10+) | `Version=[5-9]\.` 正規表現が `Version=10.0.0.0` 以上を弾けない | `Version=(?:[5-9]\|[1-9]\d+)\.` に拡張して .NET 5+ 全体を除外（`CrashLogAnalyzerService.HasBclEvidence`） |
| ログ解析優先順位 | 先行する無害/判断保留例外（`FileLoadException` 等）が後続の実際の BCL 欠損（`MissingMethodException`、`VTableSetup`）を覆い隠す | すべての一致候補に優先順位（BCL 欠損 > ゲーム/ABI/ネイティブ > ブートストラップ > 判断保留）を適用し決定的原因を選択（`CrashLogAnalyzerService.Analyze`） |
| ゲーム探索 | `*_Data` 空フォルダだけ残った削除済みゲーム残骸フォルダが「BCL ファイル欠損」として一覧表示される | `Managed`、IL2CPP メタデータ、`UnityPlayer.dll`、`*.exe` がすべてなければ残骸フォルダとみなし除外（`GameDiscoveryService.InspectGame`） |
| UI 文言 | ヘッダーが「Unity / IL2CPP Mod ローダー BCL ストリッピング診断」となっており Mono 専用範囲と食い違っていた | 「Unity Mono Mod ローダー BCL ストリッピング診断および安全移植アシスタント」に訂正（`Views/MainWindow.axaml`） |
| 性能: ログ末尾読み | `ReadLogTail` がファイル先頭から末尾まで読みながらチャンクごとに先頭を削除し O(N²) ボトルネック発生 | `stream.CanSeek` 時にファイル末尾から `maxCharacters * 4 + 4096` バイトだけシークし UTF-8 文字境界を合わせて読む O(maxCharacters) 方式へ転換（`GameDiscoveryService.ReadLogTail`） |
| 性能: ディレクトリ比較 | `CompareDirectories` が逐次実行 + `ReadingMode.Immediate` + サイズが異なるファイルでも SHA-256 計算 | `ReadingMode.Deferred`、ファイルサイズ不一致時は SHA-256 省略、`Parallel.For` 並列解析適用（`BclAssemblyInspectorService`） |
| 性能: 大量ゲームスキャン | `GameDiscoveryViewModel.DiscoverAsync` がバッチ内ゲームをシングルスレッドで順次検査 | スレッドセーフな `BclStrippingDetectorService` を `Parallel.For`（最大 8 スレッド）で並列実行（`GameDiscoveryViewModel.DiscoverAsync`） |
| ビルド品質 | `BugReproTests.cs` の `xUnit1031` 同期ブロッキング警告 | `async Task` + `await session.Dispatch(...)` で整理しビルド警告 0 件達成 |

---

## 5. 要確認（残りの既知の問題・未修正）

| 番号 | 領域 | 問題 | 場所 |
|:---:|---|---|---|
| **1** | ドナー選定 | ドナー自動探索は `mscorlib` のみ検査します。ドナーの `System.Core.dll` 等その他の BCL が削られていても候補に上がり、エンジン（`mono-2.0-bdwgc.dll`）互換性は検証しません（同じ LTS 系列という根拠のみ使用）。「比較用 Donor に指定」ボタンも依然として無検査でパスのみ渡します | `DonorSearchService`, `GameDiscoveryViewModel.UseAsDonor` |
| **2** | 自動選択 | 推奨基準が「ドナー側のファイルが大きい」ことです。サイズが同じか小さくても特定 API だけが削られているケースは見逃します。ゲームにない主要 BCL は一覧に通知するだけで自動選択しません | `BclAssemblyInspectorService.CompareDirectories` |
| **3** | 検知・比較 | 手動移植時に残した `.dll.orig` 原本を読まないため、すでに移植したゲームの元の状態をアプリで確認できません | `BclStrippingDetectorService`, `BclAssemblyInspectorService` |
| **4** | 診断範囲 | ゲームにバンドルされたサードパーティ DLL（例: `ZString.dll`）が削られたケースを診断しません。検知器は `mscorlib`・`System.Core` のみを見て、ログ解析器は `System.*` 以外の VTable エラーを判断保留にします。`Invalid type ... for instance field` 形式は認識しません | `BclStrippingDetectorService`, `CrashLogAnalyzerService` |
| **5** | リファクタリング候補 | `CrashLogAnalyzerService.IsGameSpecificMember` は `game`・`player`・`stage` などの部分文字列ヒューリスティックのため誤分類の余地があります。`ClassifyCrash` も分岐が長く例外種類別ハンドラへ分割できます。挙動が変わるため回帰テストを増やしてから進めてください | `CrashLogAnalyzerService` |
| **6** | バックアップ費用 | 移植バックアップが `Managed` 最上位ファイルをすべてコピーしてから読み直してハッシュ計算します。置換対象 DLL だけコピーすれば減りますが、一般的なスナップショット復元の意味が変わるため保留しました | `BclTransplantService.CreateBackup` |

### 性能改善記録（2026-11-23 監査および 2026-11-26 v1.1.0）
* `GameDiscoveryService.Discover`: ゲームフォルダ検査（`InspectGame`）を並列（最大 8）で実行します。パス収集・重複排除は順次、結果は名前順ソート、警告はソートして出力順序を維持します。
* `DonorSearchService.Find`: 上位 30 候補の `mscorlib` 精密解析を並列でキャッシュに満たしたあと順位順に判定するため、結果は従来と同一です。
* `GameDiscoveryService.InspectGame` の `app.info` 読み取りは空 `catch` を IO/権限エラーに絞り込みました。
* `BclTransplantService`: `EnsureWritable` と `SafeDelete` によりファイル ReadOnly 属性に起因する書き込み/削除失敗を根本遮断し、Steam アップデート耐性を強化しました。
* `AssemblyDiffViewModel` & `TransplantViewModel`: `ScanAsync()`、`ExecuteTransplantAsync()`、`RestoreLastBackupAsync()` を追加し、`IsScanning`、`IsTransplanting` 状態バインディングを提供して大容量ディレクトリ比較および移植作業時の UI フリーズを防止しました。

---

## 6. 今後のアーキテクチャおよび UI/UX 改善ロードマップ

### 🔎 ドナー自動探索（実装済み · `DonorSearchService`）
* 同じ Unity LTS 系列でパッチが近いゲームと Unity エディタ Mono プロファイルを候補に集め、`Module.GetPEKind` が生きていて `mscorlib` メソッド数が最も多いものを優先提示します。`mono-2.0-bdwgc.dll` サイズの一致は同じエンジンを意味しないため基準に使いません。
* Unity バージョンは `UnityPlayer.dll` バージョンリソース → `*_Data/globalgamemanagers` に埋め込まれた文字列の順に読み取ります。別 LTS 系列・バージョン未確認の候補はパスへ自動入力しません。
* 残課題: 選んだドナーと対象の `Managed` フォルダをサイズで比較し、**差し替えるファイル一覧まで**提案すること（現在はドナーフォルダのみ決め、ファイル選択は比較タブで手動）。

### 🚀 非同期 I/O 移行（UI フリーズ解消）
* `AssemblyDiffViewModel.ScanCommand` と `TransplantViewModel.ExecuteTransplantCommand` を `[RelayCommand]` から `AsyncRelayCommand`（`Task.Run`）へ移行。
* ファイル数が多い大容量ゲーム処理時に UI が応答なし状態にならないよう、プログレスバー（`ProgressBar`）およびキャンセルトークン（`CancellationToken`）を連携。

### 📁 フォルダ選択ダイアログ (`FolderPicker`) 導入
* Avalonia の `TopLevel.GetTopLevel(this).StorageProvider.OpenFolderPickerAsync()` をバインドし、パス直接入力の手間を解消。
* 最近使った Donor BCL パスおよびゲームパスの履歴/お気に入り保存機能。

### 🛡️ マルチバックアップ管理 (Backup History Manager)
* 現在は最後のバックアップパスのみをアプリメモリに保持します。親ディレクトリの `.bcl-backup.json` 群をスキャンしてバックアップ作成日時、コピーされたファイル数、対象パスをテーブル形式で可視化。
* 任意の時点のバックアップを選択してロールバックできるスナップショット復元 UI を提供。
