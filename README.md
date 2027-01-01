# Snap.Hutao.Remastered-Archive

> [!NOTE]
> **本リポジトリについて**
>
> - **非公式メンテナンス版および利用上の注意**：`Snap.Hutao.Remastered-Archive` は独立して維持管理されている非公式オープンソース派生版であり、オリジナル開発チームとは一切関係ありません。ソフトウェアの安全性・信頼性およびゲームアカウントへの影響（アカウント停止リスクを含む）について保証はいたしかねます。内容をご確認のうえ自己責任でご利用ください。
> - **ソースコードとビルド**：大部分の基盤コードを継承しつつ、Windows x64（Native AOT）向けのインストール不要ポータブル構成として公開しています。独自ビルドや改変を行う場合は自由にフォークしてご利用いただけます。
> - **ゲームバージョン対応（インジェクションおよびフレームレート解除）**：原神 **7.3** 環境では、端末内にすでにある正規の旧コンポーネントをオフライン検証・統合して従来のインジェクション機能を利用できます。**7.4 以降**は旧インジェクション DLL には対応せず、[`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock)（MIT ライセンス）による**独立フレームレート上限解除**のみ継続提供します（インジェクション総スイッチはオフのままで動作します）。
> - **配布と検証**：配布ファイルは必ず本リポジトリの [Releases](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases) から取得し、同梱の `SHA256SUMS.txt` でハッシュ値を確認してください。

Windows x64 環境でそのまま起動できる、インストール不要の原神向けポータブルツールキットです。ゲーム起動、リアルタイムノート確認、祈願履歴・アチーブメント管理、キャラクター育成計画、公開統計の閲覧を 1 つのアプリで行えます。

## エディションの選択

| エディション | 特徴と用途 |
| :--- | :--- |
| **[`2.0.0` Material Design 3（推奨・`Latest`）](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/latest)** | グループ化されたサイドナビゲーション、クイックダッシュボード、全 20 ワークスペース間の関連ページ遷移、明暗テーマ対応壁紙サーフェス、オンラインホームお知らせ、独立フレームレート解除タブを備えた最新 MD3 版です。 |
| **[`1.0.2` Monochrom Precision 版（並行系統）](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.2)** | 精密単色ビジュアル言語とオープンソース注入基盤（`UnlockerIsland-Lite`）を備えた並行系統版です（`1.0.x` 系統内で独立更新）。 |
| **[`0.1.3` クラシック WinUI 3（並行系統）](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3)** | 従来の操作レイアウトを維持したクラシック版です（`0.1.x` 系統内で独立更新）。 |

## はじめに

1. [最新リリース（`2.0.0`）](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/latest) の **Assets** から `Snap.Hutao.Remastered-Archive-2.0.0-Portable-Full-win-x64.zip` と同じリリースの `SHA256SUMS.txt` をダウンロードします。本ビルドは未署名のため、PowerShell の `Get-FileHash` で SHA-256 を照合してください。
2. 書き込み権限のある独立フォルダへ**すべて展開**します。**別系統のエディションとはフォルダを分けて配置してください。** ルートの `Snap.Hutao.Portable.exe` を起動します（初回起動時に Windows が管理者権限の確認を表示する場合があります）。
3. **ゲームを起動 → ゲームパス** から、中国本土版は `YuanShen.exe`、グローバル版は `GenshinImpact.exe` を選択します（HoYoPlay ランチャー本体は指定しないでください）。
4. MD3 版ではサイドバー上部からゲーム起動やリアルタイムノートへ素早くアクセスでき、サイドバーを展開するとラベル全体が表示されます。壁紙は **設定 → 外観 → 背景画像** から Bing 毎日の画像・公式ランチャー壁紙・ローカルランダム画像を選択できます（フォルダに画像を 1 枚だけ置くと固定壁紙になります）。切り替わらない場合はアプリを再起動してください。

## サイレント自動更新とデータバックアップ

- **系統分離サイレント更新**：各系統（`2.0.x`・`1.0.x`・`0.1.x`）は同一メジャー系列内のリリースのみを自動追従します。`Snap.Hutao.Portable.exe` 起動時に新バージョンを検知すると、永久リポジトリ ID `1512115161` を経由し、確認ダイアログやコンソール画面を出さずに `Update-Portable.cmd -Silent` でバックグラウンド更新を行います（SHA-256 必須照合・ログ記録先 `Snap.Hutao.Data\updater.log`・失敗時は既存版へフォールバック起動）。
- **バックアップとデータ移行**：別系統へデータを移行する場合はアプリを完全終了（トレイ含む）し、`Snap.Hutao.Data` を別フォルダへバックアップ・複製したうえで設定内のデータベースパスを確認してください。旧クラウドバックアップサービスは利用できないため、祈願履歴は UIGF 形式で定期的にローカルエクスポートして保管することを推奨します。

## ドキュメント・リンク

- [ポータブル版詳細ガイド（`docs/PORTABLE.md`）](docs/PORTABLE.md)
- [オンライン機能・公開データソース・トラブルシューティング（`docs/SERVICES.md`）](docs/SERVICES.md)
- [ホームお知らせ設定ガイド（`announcements/README.md`）](announcements/README.md)
- [更新履歴（`CHANGELOG.md`）](CHANGELOG.md)
- [全リリース一覧](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases)
- [開発・貢献ガイド（`CONTRIBUTING.md`）](CONTRIBUTING.md) · [セキュリティポリシー（`SECURITY.md`）](SECURITY.md) · [行動規範（`CODE_OF_CONDUCT.md`）](CODE_OF_CONDUCT.md) · [ライセンス（MIT）](LICENSE)
