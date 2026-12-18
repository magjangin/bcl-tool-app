[한국어](../docs/03-crash-diagnosis-and-patterns.md) · [English](../docs-en/03-crash-diagnosis-and-patterns.md) · [日本語](../docs-ja/03-crash-diagnosis-and-patterns.md) · [简体中文](../docs-zh-CN/03-crash-diagnosis-and-patterns.md)

> このドキュメントは韓国語版の翻訳です。

# 03. クラッシュログ診断パターン (Crash Diagnosis & Patterns)

## 1. 概要
MelonLoader や Unity エンジンでクラッシュが発生した際、ログファイル（`MelonLoader/Latest.log`, `Player.log` 等）を解析してクラッシュの根本原因を判定し、**「この問題が BCL 移植で解決可能な問題かどうか」**を即座に識別します。

---

## 2. クラッシュ分類基準 (`CrashCategory`)

ログ全体から**最初にパターンが一致した 1 行**だけを見て判定します。分類名はコード内の `CrashCategory` 値です。

```mermaid
graph TD
    A[最初に一致した行] --> B{例外パターン}
    B -->|MissingMethod / TypeLoad / VTable setup| C{対象型またはアセンブリ}
    C -->|il2cpp runtime icall| K[NativeOrJniIssue<br>移植不可]
    C -->|Assembly-CSharp 等のゲームコード名| E[GameCodeStripping<br>移植不可]
    C -->|System.* / mscorlib / netstandard| D[BclStrippedApi<br>移植候補]
    C -->|サードパーティ/Mod 型, NuGet パッケージ, Version 5~9| U[NormalOrUnknown<br>判断保留]
    B -->|FileNotFound| F{欠損アセンブリ}
    F -->|System.* BCL| G[BclMissingAssembly<br>移植候補]
    F -->|サードパーティライブラリ / Mod| U
    B -->|FileLoad| U
    B -->|BadImageFormat| I[InteropAbiMismatch<br>32/64 ビット不一致または破損]
    B -->|MelonLoader Bootstrap Failure / BepInEx Fatal| J[LoaderBootstrap]
    B -->|SIGSEGV / Native| K
```

* ゲームの `Managed` パスが分かっている場合（検知タブの「最新ログ分析」）は `mscorlib` バージョンも確認します。`mscorlib` 2.x ゲームで `Array.Empty` のような .NET 4.6+ API がないというエラーはストリッピングではなくプロファイル差であるため、`NormalOrUnknown` に変更します。
* ゲームコードかどうかの判定は名前ヒューリスティック（`game`, `player`, `controller` 等の含有有無）で行うため、誤判定する場合があります。

---

## 3. 主な例外シグネチャと正規表現分析

### 1) `MissingMethodException`（メソッド欠損）
* **BCL ストリッピング例**:
  ```text
  [MelonLoader] [ERROR] System.MissingMethodException: Method not found: 'System.Collections.Generic.IEnumerable`1<!!0> System.Linq.Enumerable.Select(...)'
  ```
  - **診断**: `System.Linq.Enumerable` は主要な BCL クラスであるため、Unity ビルダーが未使用メソッドと判断して削除した可能性があります。アプリは「BCL API または依存関係不一致の可能性」と表示します。
  - **解決策**: 完全な `System.Core.dll` を移植候補として検討します。バージョン不一致の可能性もあるため、`[ストリッピングゲーム検知]` タブの検査とあわせて判断してください。
* **BepInEx 6 実測例**:
  ```text
  System.MissingMethodException: void System.Reflection.Module.GetPEKind(System.Reflection.PortableExecutableKinds&,System.Reflection.ImageFileMachine&)
  ```
  - 正常な `mscorlib` には必ず存在するメソッドです。`mscorlib` のストリッピングが原因であるため、`mscorlib` を含めた移植が必要です。
* **ゲームコードストリッピング例**:
  ```text
  System.MissingMethodException: Method not found: 'PlayerController.get_Health'
  ```
  - **診断**: ゲーム固有コード（`Assembly-CSharp`）のメンバーが欠損しているケースであるため、BCL を差し替えても解決しません。Mod コードの修正または元のゲームバイナリの解析が必要です。

### 2) `TypeLoadException`（型ロード失敗）
Mono ランタイム特有のトークンベースエラー形式に対応しています:
* **標準形式**:
  ```text
  System.TypeLoadException: Could not load type 'System.Linq.Expressions.Expression' from assembly 'System.Core, Version=4.0.0.0...'
  ```
* **Mono トークン形式**:
  ```text
  System.TypeLoadException: Could not resolve type with token 01000015 from typeref (expected class 'System.Linq.Expressions.Expression' in assembly 'System.Core, ...')
  ```
  - **診断**: BCL アセンブリ自体は存在するものの、内部の型定義（Type Definition）が丸ごと削除された状態です。移植候補（Candidate）に分類されます。

### 3) `VTable setup of type ... failed`（MelonLoader 実測）
* **BCL ストリッピング例**（ストリッピングされた Mono ゲーム、MelonLoader 0.6.6 / 0.7.3 実測）:
  ```text
  System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed
  ```
  - **診断**: 例外に出た型自体がないのではなく、親側である `mscorlib` の `System.Reflection.TypeInfo` で仮想メソッドが削られて VTable を構築できなかったと考えられます（ストリッピングされた原本では public メソッド 17 個中 2〜3 個しか残っていませんでした）。移植候補（`BclStrippedApi`）に分類し、`[ストリッピングゲーム検知]` タブで `Module.GetPEKind`・`TypeInfo` 欠損を確認するよう案内します。
  - `Could not load type of field ... due to: VTable setup of type ... failed` のように他のメッセージ内に含まれている場合も認識します。
* **サードパーティライブラリ例**（BCL 対象外）:
  ```text
  System.TypeLoadException: VTable setup of type Cysharp.Text.Utf16ValueStringBuilder failed
  ```
  - `System.*` 以外の型は判断保留（`NormalOrUnknown`）とします。ゲームにバンドルされたサードパーティ DLL（例: `ZString.dll`）が削られたケースである可能性があり、本ツールはまだこのケースを個別に診断しません。

### 4) `FileNotFoundException`（アセンブリ欠損）
* **BCL アセンブリ欠損**:
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'System.Data, Version=4.0.0.0...'
  ```
  - ゲームの `Managed` フォルダに該当 BCL ファイル自体が配布されていないケースです。Donor から該当アセンブリをコピーすることを検討します。`System.Runtime.CompilerServices.Unsafe`、`System.Memory` のような NuGet パッケージアセンブリと Version 5〜9 アセンブリ（.NET 5〜9）は Mod が直接同梱すべきものであるため、移植候補から除外します。
* **外部依存欠損（BCL 対象外）**:
  ```text
  System.IO.FileNotFoundException: Could not load file or assembly 'Newtonsoft.Json, Version=13.0.0.0...'
  ```
  - Mod 制作者が `UserLibs` や Mod パッケージへ同梱すべきサードパーティライブラリを漏らしているケースです。BCL 移植対象から除外されます。

### 5) `BadImageFormatException`（ビット不一致または破損）
* 64 ビットゲームプロセスに 32 ビット Mod DLL を入れたり、逆に 32 ビットプロセスへ 64 ビットバイナリをロードしようとしたりすると発生します。アセンブリのビルドターゲットアーキテクチャ（x86/x64）を確認する必要があります。
