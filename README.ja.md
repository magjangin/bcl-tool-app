[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

<p align="center">
  <img src="Assets/app-icon.png" width="128" height="128" alt="BCL Tool App Logo" />
</p>

# BCL Porting & Mod Crash Assistant (BCL Tool App)

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0%20LTS-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Avalonia UI 12](https://img.shields.io/badge/Avalonia%20UI-12.2-purple?logo=avalonia)](https://avaloniaui.net/)
[![Release](https://img.shields.io/badge/Release-v1.3.0-blue)](https://github.com/magjangin/bcl-tool-app/releases)
[![Tests](https://img.shields.io/badge/Tests-114%20passed-brightgreen)](#3-テストの実行105-個のテストがすべて成功)

Unity ゲームの MOD 制作（MelonLoader、BepInEx など）において、Unity の **マネージドコードストリッピング（Managed Code Stripping）** によって発生する BCL（Base Class Library: `mscorlib.dll`、`System.Core.dll` など）の欠落や MOD ローダーのブートストラップ失敗/クラッシュを、オフラインで安全に検出・診断・復旧（移植）するクロスプラットフォーム GUI デスクトップツールです。

---

## 🌟 主な特徴

- **純粋な静的解析（`Mono.Cecil`）**: ゲームバイナリを直接実行せずに、PE アセンブリのメタデータ、型、メソッドシグネチャをオフラインで安全に検査します。
- **SHA-256 による整合性チェックと自動ロールバック**: ファイルの移植時に、元のファイルのハッシュに基づくバックアップ（`.bcl-backup.json`）を自動生成し、コピー中のエラーや検証失敗が起きた場合は置き換えたファイルを元に戻します。これはアプリの実行中に起きたエラーに限られ、強制終了や電源断まで保証するトランザクションではありません。
- **レスポンシブでモダンなデスクトップ UI**: Avalonia UI 12 + CommunityToolkit.Mvvm ベースの、軽量で直感的なインターフェースを提供します。

---

## 🛠️ コア機能（4 つのモジュール）

### 1. 🔍 ストリッピングされたゲームの自動検出（`Game Discovery & Stripping Detector`）
- Steam ライブラリ（`libraryfolders.vdf`、Windows レジストリ）をスキャンして、インストール済みの Unity Mono ゲームを自動で探します。
- `mscorlib.dll` と `System.Core.dll` における **17 個のサンプル API** の有無を Cecil で静的に検査し、ストリッピングが疑われるゲームを選別します。MOD ローダーが実際に失敗する `Module.GetPEKind`・`TypeInfo` の仮想メソッドと、一般的な BCL API（Activator、Reflection、DynamicMethod、ILGenerator、LINQ、Expression など）をあわせて確認します。`TypeInfo` のサンプルは .NET 4.x プロファイル（mscorlib 4.0）にのみ適用します。
- メソッド名だけでなく、ジェネリック引数の数やパラメーター型のシグネチャまで照合するため、特定のオーバーロードだけが削除されたケースも正確に検出します。

### 2. 🩺 クラッシュログ診断ツール（`Crash Log Analyzer`）
- MelonLoader（`Latest.log`）、BepInEx（`LogOutput.log`）、Unity の `Player.log` のスタックトレースをパースします。
- BCL の欠落（`MissingMethodException`、`TypeLoadException`、MelonLoader の `VTable setup of type ... failed`、`FileNotFoundException`）、エンジン内部の icall、MOD ローダーのブートストラップ失敗、ランタイムプロファイル（.NET 2.0 vs .NET 4.6+）の不一致を自動で分類し、それぞれに合った解決ガイドを提供します。

### 3. ⚖️ アセンブリ比較ツール（`Assembly Diff Inspector`）
- **⚡ 自動準備（一括）**: ゲームのインストールフォルダのパスを貼り付けてボタンを 1 つ押すだけで、①`Managed` パスの解決（`*_Data`・実行ファイル・引用符付きパスのいずれも認識）→ ②ドナーの自動探索 → ③ディレクトリ比較 → ④置き換える BCL の自動チェックまで進み、残る作業は [3. 安全な移植] タブ（`3. 안전 이식`）で実行することだけです。
- **ドナーの自動検索**: 対象ゲームの Unity バージョン（`UnityPlayer.dll` のバージョンリソースまたは `*_Data/globalgamemanagers`）と mscorlib プロファイルを読み取り、インストール済みのゲームと Unity エディタの Mono プロファイルの中から、**同じ LTS 系列 · mscorlib が完全（`Module.GetPEKind` を持ち、メソッド数が最大）· パッチが近い** ドナーを順位付けして提示します。同じ LTS 系列の候補だけを自動適用し、別系列やバージョン未確認の候補は一覧に表示するだけです。
- **推奨 BCL の自動選択**: ドナー側のほうがより完全な BCL ファイルだけをチェックします（例: `mscorlib.dll 2,729,472B → 4,632,064B`）。ドナーゲームの `Assembly-CSharp.dll`・`UnityEngine.*.dll` はそもそも移植できず、`System.Memory.dll` のような NuGet パッケージは BCL として扱いません。
- 対象とドナーの DLL 一覧、バージョン、ファイルサイズの変化、SHA-256 ハッシュの差分を表で表示します。既定では BCL アセンブリのみを表示します（ドナーゲームの数百個の DLL に埋もれないようにするため）。
- 型/メソッドシグネチャによるシンボル検索に対応しており、特定の API が両方のアセンブリに存在するかをすぐに照合できます。

### 4. 🛡️ 安全な移植と復元（`Safe Transplant & Restore`）
- ドナーゲームの正常な BCL DLL を対象ゲームへ安全にコピー/移植します。
- 移植前に、対象ゲームの元の状態をメタデータとともに自動でバックアップします。
- 移植の途中でエラーが発生した場合は即座に以前の状態へ自動ロールバックし、ワンクリックで元の状態に復元できます。
- 移植のバックアップは実際に置き換えたファイルだけを元に戻し、新たに追加した DLL だけを削除する（ファイルを追加しただけの移植も含む）ため、移植後の Steam アップデートで変更されたゲームコード（`Assembly-CSharp.dll` など）には触れません。

---

## 🧱 技術スタックとアーキテクチャ

| 構成要素 | 技術スタック | 説明 |
|---|---|---|
| **ランタイムフレームワーク** | **.NET 8 (LTS)** | 高性能なファイル I/O と最新の C# 言語機能を活用 |
| **UI フレームワーク** | **Avalonia UI 12** | クロスプラットフォームの XAML デスクトップ UI（Fluent Theme） |
| **MVVM パターン** | **CommunityToolkit.Mvvm** | `[ObservableProperty]`、`[RelayCommand]` ベースのクリーンアーキテクチャ |
| **静的解析エンジン** | **Mono.Cecil 0.11.6** | ゲームを実行しない PE アセンブリのメタデータ解析 |
| **ユニットテスト** | **xUnit + Avalonia.Headless** | 非ヘッドレスのユニットテストと UI のヘッドレスセッションテスト（105 個のテスト） |

---

## 🚀 ビルドと実行方法

### 前提条件
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 以降

### 1. リポジトリのクローン
```bash
git clone https://github.com/magjangin/bcl-tool-app.git
cd bcl-tool-app
```

### 2. プロジェクトのビルド
```powershell
dotnet build BclToolApp.sln -c Release
```

### 3. テストの実行（105 個のテストがすべて成功）
```powershell
dotnet test BclToolApp.sln -p:UsedAvaloniaProducts= -v:minimal
```

### 4. アプリケーションの実行
```powershell
dotnet run --project BclToolApp.csproj
```
または、ビルドされた実行ファイルを直接実行します:
`bin\Release\net8.0\BclToolApp.exe`

---

## 📖 ドキュメント（Documentation）

詳しいアーキテクチャと MOD 制作ガイドは [`docs-ja/`](docs-ja/) フォルダを参照してください:
- [01. ツールの概要とアーキテクチャ](docs-ja/01-tool-overview-and-architecture.md)
- [02. MelonLoader BCL ストリッピングガイド](docs-ja/02-melonloader-bcl-stripping-guide.md)
- [03. クラッシュ診断とパターン分析](docs-ja/03-crash-diagnosis-and-patterns.md)
- [04. 安全なバックアップと整合性管理](docs-ja/04-safety-backup-and-integrity.md)
- [05. 既知の問題と改善ロードマップ](docs-ja/05-known-issues-and-improvements.md)
- [インストール済み Unity ゲーム 813 本のストリッピング検査結果](STRIPPING_RESULTS.ja.md)

---

## ⚠️ 注意事項

1. **Mono 専用の解析**: 本ツールの BCL 検査は Unity の **Mono** ランタイムのゲームを対象としています。IL2CPP 環境は C++ に事前コンパイルされるため、マネージド DLL をコピーするだけでは AOT ストリッピングを復旧できません。
2. **自動で見つかったドナーでも、最終確認は人が行う必要があります**: [ドナーの自動検索]（`도너 자동 찾기`）は Unity の LTS 系列・パッチの距離・mscorlib の完全性で候補を絞り込みますが、エンジンバイナリが実際に互換かどうかは検証しません（同じ系列内でも `mono-2.0-bdwgc.dll` はメガバイト単位で異なります）。自動適用後も候補の根拠を確認し、移植前のバックアップを残しておいてください。基準と実測事例は [02. ストリッピングガイド](docs-ja/02-melonloader-bcl-stripping-guide.md#4-donor-bcl-選定のコツと注意事項) にあります。
3. **mscorlib の置き換えに注意**: `mscorlib.dll` はランタイムエンジン（Mono）と密接に結びついているため、エンジンが合わないドナーを使うとゲームが起動しなくなることがあります。ただし MOD ローダーのクラッシュの原因はほとんどが mscorlib にあるため、付属の DLL だけを置き換えても解決しない場合が多いです。
