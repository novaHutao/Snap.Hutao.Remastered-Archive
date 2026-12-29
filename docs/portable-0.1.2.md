# Snap.Hutao.Remastered-Archive Portable Guide (`0.1.2`) / ポータブル版ガイド

Portable Windows x64 (Native AOT) build from `release/0.1.2` of `novaHutao/Snap.Hutao.Remastered-Archive`.  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/0.1.2` ブランチからビルドした Windows x64（Native AOT）向けインストール不要版です。

## Quick Start & Silent Auto-Update / 基本的な使い方とサイレント更新

- **Fresh Setup / 初回導入**: Extract the full archive to a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored locally in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動します。個人データは `Snap.Hutao.Data` に保存されます。
- **Silent Auto-Update / サイレント自動更新**: On launch (or via **Settings → Check Update**), newer releases on `novaHutao/Snap.Hutao.Remastered-Archive` (with permanent Repo ID `1512115161` fallback and 5-hop redirect handling) trigger `Update-Portable.cmd -Silent` hidden in the background with no popups or console windows, logging to `Snap.Hutao.Data\updater.log` and keeping `Snap.Hutao.Data`, `BundledMetadata`, `BundledImages`, and `App\OfflineContentDelivery`. / 起動時または設定画面の更新確認から、確認ダイアログやコンソール画面なしでバックグラウンド自動更新を実行します（永久リポジトリ ID `1512115161` フォールバック・最大 5 ホップリダイレクト対応・ログ記録先 `Snap.Hutao.Data\updater.log`）。

## Highlights (`0.1.2`) / 主な変更点

- **Public Statistics & Home Feeds / 公開統計とホーム情報源の復旧**: Restored Floor 12 Spiral Abyss statistics, public wish statistics & pity prediction (no Hutao Passport gate), community Wiki weapon/artifact/team collocations, home announcements with fallback mirrors, public activity calendar/banner fallbacks, live character birthday notices, and monthly check-in reward previews; Imaginarium Theater uses fast 5s probe with local UID fallback. / 深境螺旋 12 層統計、祈願統計・天井予測、百科のおすすめ装備／編成、ホームお知らせ・イベントカレンダー・誕生日表示・ログイン報酬プレビューを代替公開データソースで復旧しました（幻想シアターは 5 秒タイムアウト＋ローカル UID フォールバック）。
- **Dead-Server Migrations / 終了ドメインからの移行**: Migrated image caching, metadata Git endpoints, Enka showcase, wallpapers, Feedback Center links, and startup changelog WebView2 away from discontinued hosts while keeping bundled offline assets prioritized. / 静的画像・メタデータ・Enka・壁紙・フィードバックリンク・起動時更新ログ WebView2 を稼働中の代替先へ移行しつつ、同梱オフラインリソースを最優先で利用します。
- **Independent FPS Unlock (`120` Default / `10–240` FPS) / 独立フレームレート上限解除**: Bundles `34736384/genshin-fps-unlock` (`3.6.1`, MIT) independently (`120` FPS foreground default, unified `10–240` FPS range). Enabling only FPS unlock never loads `FullTrust.exe` or `UnlockerIsland_*.dll`. / `genshin-fps-unlock`（`3.6.1` / MIT）を独立モジュールとして同梱し、フォアグラウンド既定 `120` FPS・統一範囲 `10–240` FPS を適用しています。

## Integrity & License / 署名とライセンス

Binaries are unsigned; check `SHA256SUMS.txt` if SmartScreen prompts. `genshin-fps-unlock` (`3.6.1`) is MIT-licensed (Copyright `34736384`), with the full text included at `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.  
本ビルドは未署名のため、SmartScreen 警告時は `SHA256SUMS.txt` でハッシュ値を確認してください。同梱の `genshin-fps-unlock`（`3.6.1`）は MIT ライセンス（Copyright `34736384`）に従い、`App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` に原文を同梱しています。
