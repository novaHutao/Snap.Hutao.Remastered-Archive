# Snap.Hutao.Remastered-Archive Portable Guide (`0.1.3`) / ポータブル版ガイド

Portable Windows x64 (Native AOT) primary WinUI 3 edition built from `release/0.1.3` of `novaHutao/Snap.Hutao.Remastered-Archive`.  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/0.1.3` ブランチからビルドした Windows x64（Native AOT）向けの原版 WinUI 3 ポータブル版（`0.1.3`）です。

## Quick Start & Dual-Track Silent Auto-Update / 基本的な使い方とデュアルトラック・サイレント更新

- **Fresh Setup / 初回導入**: Extract the full archive to a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored locally in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動します。個人データは `Snap.Hutao.Data` に保存されます。
- **Silent Track-Isolated Auto-Update / 系統分離サイレント自動更新**: This `0.1.x` primary WinUI 3 track strictly follows `Latest` (`0.1.x`) releases on `novaHutao/Snap.Hutao.Remastered-Archive` (with permanent Repo ID `1512115161` fallback and 5-hop redirect handling) and never switches to the parallel `1.0.x` Material Design 3 edition unless you explicitly pass `Update-Portable.cmd -Channel md3`. Updates run hidden in the background via `Update-Portable.cmd -Silent` without popups or console windows, logging to `Snap.Hutao.Data\updater.log` while preserving `Snap.Hutao.Data`, `BundledMetadata`, `BundledImages`, and `App\OfflineContentDelivery`. / 本 `0.1.x` 原版系統は `Latest`（`0.1.x`）のみを自動追従し（永久リポジトリ ID `1512115161` フォールバック・最大 5 ホップリダイレクト対応）、並行提供の Material Design 3 版（`1.0.x`）へ誤移行しません。確認ダイアログやコンソール画面を出さずにバックグラウンドでサイレント自動更新し、`Snap.Hutao.Data\updater.log` へ記録します。

## Highlights (`0.1.3`) / 主な変更点

- **Launcher Version Fix & Dual-Track Isolation / 起動時バージョン判定修正と系統分離**: Fixed false launcher update prompts by comparing `portable-version.txt` and embedded assembly version within the active track (`0.1.x` vs `1.0.x`), keeping WinUI 3 and Material Design 3 updates strictly separated. / `portable-version.txt` と実行ファイル内蔵バージョンの判定を見直し、誤った更新検知を解消するとともに `0.1.x` と `1.0.x`（MD3）の更新系統を分離しました。
- **Hot-Updatable Home Notice & Official Home Feeds / オンライン更新対応のお知らせとホーム情報源改善**: Enabled remote notice loading from `main/res/notices.json` with automatic offline fallback, and improved official home source priority for character birthdays, wish banners, events, and monthly check-in reward previews. / オンライン取得・オフラインフォールバック対応のホームお知らせを導入し、キャラクター誕生日・祈願バナー・イベントカレンダー・ログイン報酬プレビューの公式ソース優先度を改善しました。
- **Continued Foundations / 継続仕様**: Retains public Floor 12 Spiral Abyss stats, wish statistics & pity prediction, Wiki collocations, dead-server replacements, startup changelog WebView2 pointing to `novaHutao/Snap.Hutao.Remastered-Archive/releases`, and independent `34736384/genshin-fps-unlock` (`3.6.1`, MIT, `120` FPS default / `10–240` FPS range). / 深境螺旋 12 層・祈願統計・百科編成・終了サーバー移行・起動時更新ログリンク・独立 `genshin-fps-unlock`（`3.6.1` / MIT、既定 `120` FPS・`10–240` FPS）を引き続き収録しています。

## Integrity & License / 署名とライセンス

Binaries are unsigned; verify hashes against `SHA256SUMS.txt` if SmartScreen prompts. `genshin-fps-unlock` (`3.6.1`) is MIT-licensed (Copyright `34736384`), with the full text at `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.  
本ビルドは未署名のため、SmartScreen 警告時は `SHA256SUMS.txt` でハッシュ値を確認してください。同梱の `genshin-fps-unlock`（`3.6.1`）は MIT ライセンス（Copyright `34736384`）に従い、`App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` に原文を収録しています。
