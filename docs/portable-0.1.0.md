# Snap Hutao Remastered 0.1.0 · Windows x64 ポータブル版（プログラム内部バージョン 0.1.0.1226）

本ポータブル版は `novaHutao/Snap.Hutao.AGY` の `release/0.1.0` ブランチをベースにビルドされた Windows x64 向けインストール不要版です。展開後すぐに利用できます。

## 主な特徴

### 1. ローカルの旧インジェクションコンポーネント自動検出・統合（`Snap.ContentDelivery`）

- 「フレームレート制限解除」以外の旧 Island インジェクション機能を有効にしてゲームを起動する際、**PC 内の一般的な胡桃フォルダを自動スキャン**します（現在および過去の `DataDirectory\Repository\Snap.ContentDelivery`、`Documents\Hutao*`、`%LOCALAPPDATA%\SnapHutaoRemastered`、`%LOCALAPPDATA%\Packages\*Hutao*`、およびポータブル版と同階層の兄弟フォルダ）。
- 検出した `Snap.Hutao.Remastered.FullTrust.exe` と `Snap.Hutao.Remastered.UnlockerIsland_<ver>.dll` に対して **x64 PE アーキテクチャ検証 + SHA-256 検証** を行い、`App\OfflineContentDelivery` へアトミックに統合して `SHA256SUMS.txt` を生成します。
- `OfflineContentDelivery.IsEnabled` は動的判定のため、実行中の統合後すぐに反映され、再起動は不要です。有効なコンポーネントが見つからない場合、空のディレクトリは作成しません。
- `Update-Portable.cmd` にも同様の自動検出・統合を組み込んでおり、`App` 更新時に自動で実行されます（エラー時はスキップし、更新自体は中断しません）。

### 2. わかりやすいガイド付きエラー表示

- 旧インジェクションコンポーネントの欠落、スナップショット検証失敗、ゲームバージョンの競合・非対応（7.4 以降の案内を含む）、または独立フレームレート解除ツールの欠落時に、有効になっている項目名・ローカル検出済みバージョン・解決手順を案内します（プログラム本体内の案内表示は元の仕様のままです）。
- ポータブル版では既定で非公開／終了済みの `Snap.ContentDelivery` リポジトリへのオンライン同期を行いません（明示的に試行する場合は環境変数 `SNAP_HUTAO_ALLOW_REMOTE_CONTENT_DELIVERY=1` を設定してください）。

### 3. 独立フレームレート上限解除・内蔵ワンクリック更新・オフラインリソース

- **独立フレームレート上限解除**：オープンソースの [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock)（v3.6.1、MIT ライセンス）を同梱しています。フレームレート解除のみ有効にした場合、`FullTrust.exe`・`Snap.ContentDelivery`・`UnlockerIsland_*.dll` は一切読み込みません。
- **内蔵ワンクリック更新（`Update-Portable.cmd`）**：`novaHutao/Snap.Hutao.AGY` の Releases から最新版を自動取得し、`SHA256SUMS.txt` 検証後に `Snap.Hutao.Data` と `App\OfflineContentDelivery` を保持したまま更新します。
- **オフラインリソース同梱 & 初回起動ウィザードのスキップ**：完全版には 15 言語の Proto メタデータおよび 23 カテゴリの静的アイコンリソースを同梱しており、オフライン環境でも利用可能です。初回起動時はそのままメイン画面へ遷移し、**設定 → ストレージ → 静的・オフラインリソース** から管理できます。

## 使用方法

1. **初回利用**：完全版パックを書き込み権限のある独立フォルダへ**すべて展開**し、**`Snap.Hutao.Portable.exe`** をダブルクリックして起動します。
2. **更新方法**：フォルダ内の **`Update-Portable.cmd`** をダブルクリック（または起動時の更新通知を承認）すると、軽量な差分更新パックを自動ダウンロードし、`Snap.Hutao.Data` を保持したまま更新されます。
3. **7.3 で旧インジェクション機能を利用する場合**：自動スキャンで検出されない場合は、旧版の `Snap.Hutao.Remastered.FullTrust.exe` と対応バージョンの `UnlockerIsland_*.dll` を `Snap.Hutao.Data\Repository\Snap.ContentDelivery` に配置して再度起動してください。

## トラブルシューティング

1. **通常のゲーム起動＋フレームレート解除のみ利用したい場合（7.3 / 7.4 以降共通）**：
   - **ゲームを起動 → インジェクション機能**（**起動プリセット**も確認）から、**「フレームレート制限解除」以外の旧インジェクション項目をすべてオフ**にしてください。
2. **旧インジェクションコンポーネントを手動で統合したい場合（7.3）**：
   ```powershell
   python Prepare-OfflineContentDelivery.py --source "<旧コンポーネントのフォルダパス>" --app-dir ".\App" --game-version "7.3.0" --confirm-authorized-source
   ```
3. **オフライン注入スナップショットの検証失敗**：`App\OfflineContentDelivery` を削除して再試行するか、`Prepare-OfflineContentDelivery.py` を再実行してください。
4. **独立フレームレート解除ツールの欠落／読み込みエラー**：ウイルス対策ソフトによる `App\FpsUnlocker\UnlockerStub.dll` や `Snap.Hutao.FpsUnlocker.exe` の誤検知・隔離を確認し、必要に応じて `Update-Portable.cmd -Force` を実行してください。

## ライセンスと注意事項

- `genshin-fps-unlock` は MIT ライセンス（著作権者：`34736384`）に従い、`App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` に原文を同梱しています。
- 本ビルドは未署名のため、Windows SmartScreen の警告が表示される場合があります。利用前に `SHA256SUMS.txt` でハッシュ値を確認してください。
