[한국어](../docs/01-tool-overview-and-architecture.md) · [English](../docs-en/01-tool-overview-and-architecture.md) · [日本語](../docs-ja/01-tool-overview-and-architecture.md) · [简体中文](../docs-zh-CN/01-tool-overview-and-architecture.md)

> このドキュメントは韓国語版の翻訳です。

# 01. ツールの概要とアーキテクチャ (Tool Overview & Architecture)

## 1. 概要
**BCL Porting & Mod Crash Assistant** は、Unity ゲームのモディング時に頻発する BCL ストリッピングに起因する Mod ローダーのブートストラップ失敗およびランタイムクラッシュを、オフラインで安全に診断・修復するための専門ツールです。

- **基本哲学**: 
  - ゲームバイナリを直接実行せず、**純粋な静的解析（`Mono.Cecil`）**のみでリスク要因を検知します。
  - ファイル操作時は常に **SHA-256 ハッシュベースの整合性検証**と**自動バックアップ/自動ロールバック**を基本原則とします。

---

## 2. 技術スタックとライブラリ

| 構成要素 | 技術スタック | 説明 |
|---|---|---|
| **ランタイムフレームワーク** | **.NET 8 (LTS)** | 高性能ファイル I/O と最新 C# 言語機能の活用 |
| **UI フレームワーク** | **Avalonia UI 12** | クロスプラットフォーム XAML デスクトップ UI、レスポンシブ描画 |
| **MVVM パターン** | **CommunityToolkit.Mvvm** | `[ObservableProperty]`、`[RelayCommand]` ベースのクリーンアーキテクチャ |
| **静的解析エンジン** | **Mono.Cecil 0.11.6** | ゲーム実行なしで PE アセンブリのメタデータ、型、メソッドシグネチャを解析 |
| **テストフレームワーク** | **xUnit + Avalonia.Headless** | 非ヘッドレス単体テストおよび UI ヘッドレスセッションテストに対応 |

---

## 3. ソリューションおよびプロジェクト構成

```text
bcl tool app/
├── Assets/                          # UI リソース（アイコン等）
├── Models/                          # データモデル層
│   ├── AssemblyDiffItem.cs          # アセンブリ比較結果項目
│   ├── BclStrippingResult.cs        # ストリッピング検査結果および列挙型ステータス
│   ├── CrashDiagnosisResult.cs      # ログ診断結果およびクラッシュ分類
│   ├── DonorCandidate.cs            # ドナー候補順位および BCL プロファイル (Unity·mscorlib)
│   └── InstalledGame.cs             # 探索されたゲームインスタンス情報
├── Services/                        # ビジネスロジックおよびコアエンジン
│   ├── BclAssemblyCatalog.cs           # BCL / ゲーム・エンジンコード / NuGet パッケージ名分類
│   ├── BclAssemblyInspectorService.cs  # 両ディレクトリの比較および移植推奨判定
│   ├── BclStrippingDetectorService.cs  # 17 標本 API ベースの BCL ストリッピング静的検出
│   ├── BclTransplantService.cs         # バックアップ作成、SHA-256 検証移植およびロールバック/復元
│   ├── CrashLogAnalyzerService.cs      # MelonLoader/Player.log 正規表現診断エンジン
│   ├── DonorSearchService.cs           # Unity LTS 系列・mscorlib 完全性ベースのドナー自動探索
│   └── GameDiscoveryService.cs         # Steam ライブラリおよび Unity ゲーム自動探索
├── ViewModels/                      # MVVM ビューモデル層
│   ├── AssemblyDiffViewModel.cs     # アセンブリ比較タブ VM
│   ├── GameDiscoveryViewModel.cs    # ストリッピングゲーム自動検知タブ VM
│   ├── LogAnalyzerViewModel.cs      # クラッシュログ診断タブ VM
│   ├── MainWindowViewModel.cs       # タブナビゲーションおよび全体管理 VM
│   ├── TransplantViewModel.cs       # 安全移植および復元タブ VM
│   └── ViewModelBase.cs             # 基本 VM ベース
├── Views/                           # Avalonia XAML ビュー層
│   ├── MainWindow.axaml             # メインウィンドウ UI 定義（4 大タブ構成）
│   └── MainWindow.axaml.cs          # メインウィンドウコードビハインド
├── BclToolApp.Tests/                # 単体テストプロジェクト (xUnit)
│   ├── BclStrippingDetectorTests.cs # ストリッピング検知エンジン検証
│   ├── BugReproTests.cs             # 実環境再現バグ回帰テスト
│   ├── DiagnosticRegressionTests.cs # ログ診断器回帰テスト
│   ├── DonorSearchTests.cs          # ドナー自動探索順位・除外ルールテスト
│   ├── GameDiscoveryTests.cs        # Steam ライブラリ探索テスト
│   ├── PortingTests.cs              # 移植/バックアップ/復元・ロールバックテスト
│   └── UnitTest1.cs                 # ログ診断器基本分類テスト
└── docs/                            # 技術ドキュメント
```

---

## 4. 4 大コアモジュールの相互作用

```mermaid
sequenceDiagram
    autonumber
    actor User as ユーザー (Hwayoungwang)
    participant GD as GameDiscovery (検知)
    participant Det as StrippingDetector (検査)
    participant Log as LogAnalyzer (ログ診断)
    participant Diff as AssemblyDiff (比較)
    participant Trans as Transplant (移植)

    User->>GD: Steam ライブラリスキャン要求
    GD->>Det: 発見したゲームの Managed BCL 静的検査 (17 標本 API)
    Det-->>GD: ストリッピング疑い (Suspected) / 通過判定
    GD-->>User: 疑いゲーム一覧を優先表示

    opt クラッシュログがある場合
        User->>Log: MelonLoader/Latest.log 入力
        Log-->>User: BCL API 欠損診断およびターゲットアセンブリ提示
    end

    User->>Diff: 対象ゲームを指定（ドナーは自動探索後に順位提示、手入力も可）
    Diff-->>User: 欠損 DLL 一覧 (MissingInGame) およびバージョン比較表示
    
    User->>Trans: 安全移植を実行 (ExecuteTransplant)
    Trans->>Trans: 1) 原本 Managed フォルダ SHA-256 バックアップ (.bcl-backup.json)
    Trans->>Trans: 2) Donor DLL をメモリ検証後にコピー
    Trans->>Trans: 3) バイト整合性照合（失敗時は即座に自動ロールバック）
    Trans-->>User: 移植完了およびログ出力
```
