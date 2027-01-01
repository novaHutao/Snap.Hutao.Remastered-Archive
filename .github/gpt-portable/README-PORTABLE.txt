# Snap.Hutao.Remastered-Archive MD3 Portable Guide (2.0.0) / ポータブル版ガイド

Portable Windows x64 (Native AOT) Material Design 3 edition built from `release/2.0.0` of `novaHutao/Snap.Hutao.Remastered-Archive` (`Latest`).
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/2.0.0` ブランチからビルドした Windows x64（Native AOT）向け Material Design 3 ポータブル版（`2.0.0`・`Latest`）です。

## Quick Start & Silent Auto-Update / クイックスタートとサイレント自動更新

- **Fresh Setup / 初回導入**: Extract the full archive completely into a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data and local databases are kept in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへすべて展開し、`Snap.Hutao.Portable.exe` を起動してください。個人データとデータベースは `Snap.Hutao.Data` に保存されます。
- **Game Path / ゲームパスの設定**: In **Game Launcher -> Game Path**, choose `YuanShen.exe` (Mainland China) or `GenshinImpact.exe` (International). Do not select HoYoPlay itself. / **ゲームを起動 → ゲームパス**で `YuanShen.exe` または `GenshinImpact.exe` を指定してください。
- **Silent Track-Isolated Auto-Update / 系統分離サイレント自動更新**: At launch, `Snap.Hutao.Portable.exe` checks `2.0.x` releases on `novaHutao/Snap.Hutao.Remastered-Archive` via permanent GitHub Repository ID `1512115161` and triggers `Update-Portable.cmd -Silent` hidden in the background with no dialogs or console windows (logging to `Snap.Hutao.Data\updater.log`, preserving `Snap.Hutao.Data`, `BundledMetadata`, `BundledImages`, and `App\OfflineContentDelivery`, with strict SHA-256 verification and automatic fallback launch on error). / 起動時に永久リポジトリ ID `1512115161` を用いて `2.0.x` 系統の更新のみを検知し、確認ダイアログやコンソール画面なしでバックグラウンド自動更新を実行します（SHA-256 必須検証・ログ記録先 `Snap.Hutao.Data\updater.log`・失敗時は既存版へフォールバック起動）。

## Key Features (2.0.0) / 主な特徴

- **MD3 Dashboard, Grouped Navigation & Wallpaper Surfaces / MD3 ダッシュボード・グループ化ナビ・壁紙対応**: Grouped sidebar navigation, related destination shortcuts across 20 workspaces, and light/dark MD3 surfaces over Bing Daily Wallpaper, Official Launcher Wallpaper, or Local Random Image (**Settings -> Appearance -> Wallpaper Image**). / グループ化されたサイドバー、20 ワークスペース間の関連ページショートカット、Bing／公式／ローカル画像に対応した明暗 MD3 サーフェスを搭載しています。
- **Independent Frame Rate Unlock (120 FPS Default / 10–240 FPS) / 独立フレームレート上限解除**: Enable **Game Launcher -> Frame rate -> Unlock frame rate** without turning on Injection Options. Bundles MIT-licensed `34736384/genshin-fps-unlock` (3.6.1) with 120 FPS foreground default and 10–240 FPS range; skips `FullTrust.exe` and `UnlockerIsland_*.dll` when only FPS unlock is active. / インジェクション総スイッチをオフにしたまま独立してフレームレート解除を利用できます（既定 120 FPS・範囲 10–240 FPS、`genshin-fps-unlock` 3.6.1 / MIT 同梱）。
- **Live Home Notices & Public Statistics / オンラインホームお知らせと公開統計**: Dismissible localized Home notices loaded from `main/announcements/home.json` with 24-hour offline cache; Spiral Abyss (YShelper & Kirara Cloud), Imaginarium Theater, Paimon.moe public wish tallies, BWIKI guides, official game news, and monthly check-in preview all work while signed out. / `main/announcements/home.json` によるオンラインホームお知らせ（24 時間キャッシュ）、深境螺旋・幻想シアター・祈願公開統計・BWIKI ガイド・公式お知らせ・ログイン報酬プレビューを未ログインでも利用できます。

## Integrity & License / 署名とライセンス

Binaries are unsigned; verify archive hashes against `SHA256SUMS.txt` before granting Windows administrator consent. MIT License (`LICENSE.txt`); `genshin-fps-unlock` (3.6.1) MIT license is bundled at `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.
本ビルドは未署名のため、管理者権限を許可する前に `SHA256SUMS.txt` でハッシュ値を確認してください。MIT ライセンス（`LICENSE.txt`）および同梱 `genshin-fps-unlock`（3.6.1 / MIT）原文を収録しています。
