# 開発・コントリビューションガイド

`Snap.Hutao.Remastered-Archive` への改善提案やローカルビルドを行う際の基本手順をまとめています。

## 開発環境の準備

- **IDE**：[Visual Studio 2026 Community](https://visualstudio.microsoft.com/downloads/)（ソリューションを開くと必要なワークロードが案内されます）
- **ソリューションファイル**：`src/Snap.Hutao.Remastered/Snap.Hutao.Remastered/Snap.Hutao.Remastered.slnx`
- **ポータブルビルド**：各リリースブランチの `.github/workflows/build-portable-release.yml` に従い、Windows x64 Native AOT + .NET 11 SDK 環境でビルド・自動検証を行います。

## ブランチ運用とプルリクエスト

1. リポジトリをフォークし、作業用トピックブランチを作成します。
2. 通常の機能修正は `dev` ブランチ向け、ポータブル配布関連は対象リリースブランチ（現行 `Latest`：`release/2.0.0`、並行系統：`release/1.0.0` / `release/0.1.3`）向けにプルリクエストを作成してください。
3. 変更前には単体テスト・フィード分離テスト・XAML／バインディング検証を実行し、AOT 互換性に問題がないことを確認してください。
4. 関連する課題がある場合は、GitHub の [キーワード記法](https://docs.github.com/ja/get-started/writing-on-github/working-with-advanced-formatting/using-keywords-in-issues-and-pull-requests) で紐付けてください。

## 不具合報告時に添えてほしい情報

クラッシュや起動エラーを報告する場合は、再現手順に加えて以下の情報を記載してください（UID・Cookie・トークン・個人パスは必ず伏せてください）：

- 利用しているリリースバージョン（例：`2.0.0`、`1.0.0`、`0.1.3`）
- 再現までの操作手順と、有効化している起動オプション・フレームレート設定
- Windows イベントビューアーの `.NET Error` ログまたはエラー表示内容
