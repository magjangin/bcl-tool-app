[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> このドキュメントは韓国語版の翻訳です。

# BCL Porting & Mod Crash Assistant 技術ドキュメント (Documentation)

**BCL Porting & Mod Crash Assistant** は、Unity（Mono / IL2CPP）ベースのゲームに MelonLoader などの Mod ローダーやカスタム Mod を適用する際に発生する**マネージドコードストリッピング（Managed Code Stripping）および BCL（Base Class Library）欠損**問題を検知し、安全にアセンブリを移植（Transplant）および復元できるよう設計された専用ツールです。

---

## 📚 ドキュメント目次 (Table of Contents)

1. [**01. ツールの概要とアーキテクチャ (Tool Overview & Architecture)**](./01-tool-overview-and-architecture.md)
   - アプリ構成と技術スタック (.NET 8, Avalonia UI, Mono.Cecil)
   - 4 大コアモジュール（検知、診断、比較、移植）の詳細設計
2. [**02. MelonLoader BCL ストリッピングガイド (MelonLoader BCL Stripping Guide)**](./02-melonloader-bcl-stripping-guide.md)
   - Unity Managed Code Stripping の原理
   - MelonLoader ブートストラップおよび Mod ロード時の BCL 欠損メカニズム
   - Donor BCL 選定基準と安全な移植の実務ワークフロー
3. [**03. クラッシュログ診断パターン (Crash Diagnosis & Patterns)**](./03-crash-diagnosis-and-patterns.md)
   - `MissingMethodException`、`TypeLoadException`、`FileNotFoundException` 判定基準
   - BCL 欠損 vs ゲーム独自コード（`Assembly-CSharp`）ストリッピングの見分け方
   - 最新の MelonLoader ログパターンとネイティブクラッシュ処理
4. [**04. 安全バックアップと整合性検証 (Safety, Backup & Integrity)**](./04-safety-backup-and-integrity.md)
   - `.bcl-backup.json` マニフェスト構造
   - SHA-256 ハッシュ検証およびディスクリンク（Junction/Symlink）保護
   - 移植失敗時の自動ロールバックおよび原状回復メカニズム
5. [**05. 既知の問題と改善ロードマップ (Known Issues & Roadmap)**](./05-known-issues-and-improvements.md)
   - 解決済みの再現テストと 2026-09-24 点検で見つかった残課題
   - 非同期 I/O 移行、FolderPicker UI、マルチバックアップ管理などの改善ロードマップ

---

## ⚡ クイックスタート (Quick Start)

### ビルドおよびテスト
```powershell
# 単体テスト実行（Avalonia 製品統計例外防止オプション付き）
dotnet test BclToolApp.sln --no-restore -p:UsedAvaloniaProducts= -v:minimal

# リリースビルド実行
dotnet run --project BclToolApp.csproj -c Release
```

### 基本推奨ワークフロー
```mermaid
flowchart LR
    A[1. ストリッピングゲーム検知] --> B[Steam 自動検索 & 17 標本 API 静的検査]
    B --> C{ストリッピング疑い?}
    C -->|Yes| D[対象ゲームに指定]
    C -->|No / 手動確認| E[クラッシュログ診断]
    E --> F[2. アセンブリ比較]
    D --> F
    F --> G[自動準備: パス解決 → ドナー探索 → 比較 → 推奨 BCL チェック]
    G --> H[3. 安全移植を実行]
    H --> I[自動バックアップ作成 -> SHA-256 検証移植]
```
