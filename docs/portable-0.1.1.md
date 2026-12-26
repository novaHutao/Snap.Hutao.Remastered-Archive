# Snap.Hutao.Remastered-Archive ポータブルガイド（v0.1.1 / Build 0.1.1.1226）

`novaHutao/Snap.Hutao.Remastered-Archive` の `release/0.1.1` ブランチからビルドした Windows x64 向けインストール不要版です。解凍フォルダからそのまま利用できます。

## 基本的な使い方

- **初回起動**：完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を実行します。個人データは同階層の `Snap.Hutao.Data` に保存されます。
- **オンライン更新**：ルートフォルダの `Update-Portable.cmd` を実行すると、`novaHutao/Snap.Hutao.Remastered-Archive` の Releases から最新版を取得し、ハッシュ検証後に `Snap.Hutao.Data` と `App\OfflineContentDelivery` を維持したまま差し替えます。
- **オフラインリソース管理**：初回起動ウィザードを省略してメイン画面へ直接遷移します。同梱の 15 言語メタデータと 23 カテゴリの静的アイコンは **設定 → ストレージ → 静的・オフラインリソース** から確認できます。

## v0.1.1 の主な変更と互換性メモ

- **フレームレート既定値と範囲の統一（120 FPS / 10–240 FPS）**：新規環境やフレームレート未指定の起動プリセットではフォアグラウンド既定値を **120 FPS** とし、入力欄・オーバーレイ・プリセット・独立解除モジュール（`Snap.Hutao.FpsUnlocker.exe`）全体で **10–240 FPS** の範囲に統一しました。バックグラウンド制限は既定オフ（有効化時未保存なら 10 FPS）です。
- **名称の統一**：リポジトリ名・アプリ表示名・配布アーカイブ名を **`Snap.Hutao.Remastered-Archive`** に統一しました。
- **フレームレート上限解除（7.3 / 7.4 以降）**：[`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock)（v3.6.1 / MIT）を独立モジュールとして同梱しています。フレームレート解除のみ有効にした場合、`FullTrust.exe` や `UnlockerIsland_*.dll` は読み込まれません。
- **旧インジェクション機能（7.3 のみ）**：他のインジェクション項目を有効にすると、PC 内の既存保存先（`DataDirectory\Repository\Snap.ContentDelivery`、`Documents\Hutao*`、`%LOCALAPPDATA%\SnapHutaoRemastered`、`%LOCALAPPDATA%\Packages\*Hutao*`、隣接フォルダ）から正規バイナリを自動探索し、x64 PE・SHA-256 検証のうえ `App\OfflineContentDelivery` へ統合します。
- **リモート同期の無効化**：非公開化済みの旧リポジトリへの自動通信は既定で停止しています（明示的に試す場合のみ `SNAP_HUTAO_ALLOW_REMOTE_CONTENT_DELIVERY=1` を設定）。

## よくある対処手順

- **フレームレート解除だけで起動したい場合**：**ゲームを起動 → インジェクション機能**（および使用中の**起動プリセット**）で、「フレームレート制限解除」以外の旧インジェクション項目をすべてオフにしてください。
- **旧コンポーネントを手動統合したい場合（7.3）**：`Snap.Hutao.Data\Repository\Snap.ContentDelivery\` へファイルをコピーして再起動するか、以下を実行してください。
  ```powershell
  python Prepare-OfflineContentDelivery.py --source "<旧コンポーネントのフォルダパス>" --app-dir ".\App" --game-version "7.3.0" --confirm-authorized-source
  ```
- **検証エラーやウイルス対策ソフトの誤検知**：`App\OfflineContentDelivery` の再生成、または `App\FpsUnlocker\UnlockerStub.dll` / `Snap.Hutao.FpsUnlocker.exe` の復元・除外登録後に `Update-Portable.cmd -Force` をお試しください。

## 署名とライセンス

本ビルドにはコード署名を行っていません。SmartScreen 警告が表示された場合は、配布元の `SHA256SUMS.txt` でファイルの整合性をご確認ください。同梱の `genshin-fps-unlock` は MIT ライセンス（Copyright `34736384`）に基づき、`App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` を添付しています。
