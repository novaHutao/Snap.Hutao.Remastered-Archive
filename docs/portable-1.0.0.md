# Snap.Hutao.Remastered-Archive Material Design 3 Portable Guide (`1.0.0`) / Material Design 3 ポータブル版ガイド

Portable Windows x64 (Native AOT) **Material Design 3 Remastered** edition built from `release/1.0.0` of `novaHutao/Snap.Hutao.Remastered-Archive` (published in parallel alongside the primary `0.1.x` WinUI 3 edition; intentionally **NOT** marked as `Latest`).  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/1.0.0` ブランチからビルドした Windows x64（Native AOT）向け **Material Design 3 リマスター版**（`1.0.0`・非 `Latest` 並行配布版）です。

## Quick Start & Isolated MD3 Silent Auto-Update / 基本的な使い方と MD3 独立サイレント更新

- **Fresh Setup / 初回導入**: Extract the full archive to a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored locally in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動します。個人データは `Snap.Hutao.Data` に保存されます。
- **Isolated `1.0.x` Silent Updates / `1.0.x` 系統専用のサイレント自動更新**: `Snap.Hutao.Portable.exe`, `UpdateService`, and `Update-Portable.cmd` strictly follow `1.0.x` Material Design 3 releases on `novaHutao/Snap.Hutao.Remastered-Archive` (via GitHub Releases API, Repo ID `1512115161` fallback, and Atom feed fallback) and never switch or downgrade to the primary `0.1.x` track unless `-Channel primary` is explicitly specified. Updates run hidden in the background via `Update-Portable.cmd -Silent` without dialogs or console windows, logging to `Snap.Hutao.Data\updater.log` while preserving `Snap.Hutao.Data`, `BundledMetadata`, `BundledImages`, and `App\OfflineContentDelivery`. / `1.0.x` 系統の更新のみを追従し（GitHub API・永久リポジトリ ID `1512115161`・Atom フィードフォールバック対応）、原版（`0.1.x`）へ誤移行しません。確認ダイアログやコンソール画面を出さずにバックグラウンドでサイレント自動更新し、`Snap.Hutao.Data\updater.log` に記録します。

## Highlights (`1.0.0`) / 主な特徴

- **Full Material Design 3 UI & Tablet-Inspired Layout / 全面 Material Design 3 刷新とタブレット風レイアウト**: Removed legacy `WinUI.LiquidGlass` / `WinUI.Composition.Hlsl` dependencies and migrated 70+ XAML views to native WinUI 3 controls with MD3 surface tonal hierarchy, rounded card/pill geometry, 48px title bar chips, and spacious responsive layout. / 旧 `WinUI.LiquidGlass`・`WinUI.Composition.Hlsl` 依存を完全撤廃し、70 以上の XAML 画面をネイティブ WinUI 3 ベースの MD3 サーフェス階層・丸角カード・ピル型コントロール・タブレット風レイアウトへ全面刷新しました。
- **Dynamic Color Engine & Custom Wallpaper Balance / 動的カラーエンジンとカスタム壁紙の視認性バランス**: Built-in `M3HctColorEngine` with 10 live hot-swap seed presets (Crimson default, System Accent, Dynamic Follow Wallpaper, and all 7 elements) verified for WCAG AA contrast; preserves Bing Daily Wallpaper, Official Launcher Background, and Custom Single Image / Folder with `WallpaperScrim` and a `55%–95%` (default `74%`) visibility balance slider. / 10 種の動的テーマプリセット（再起動不要の即時反映・WCAG AA 検証済）を備え、Bing・公式・カスタム壁紙を保持したまま `55%–95%`（既定 `74%`）の視認性バランススライダーで背景と UI の両立を実現しています。
- **Complete Functional Parity / 機能面の完全継承**: Includes hot-updatable home notice (`main/res/notices.json`), public Floor 12 Spiral Abyss stats, wish statistics & pity prediction, Wiki collocations, dead-server replacements, startup changelog WebView2 pointing to `novaHutao/Snap.Hutao.Remastered-Archive/releases`, and independent `34736384/genshin-fps-unlock` (`3.6.1`, MIT, `120` FPS default / `10–240` FPS range). / オンライン更新対応ホームお知らせ、深境螺旋 12 層・祈願統計・百科編成、終了サーバー移行、起動時更新ログリンク、独立 `genshin-fps-unlock`（`3.6.1` / MIT、既定 `120` FPS・`10–240` FPS）をすべて収録しています。

## Integrity & License / 署名とライセンス

Binaries are unsigned; verify hashes against `SHA256SUMS.txt` if SmartScreen prompts. `genshin-fps-unlock` (`3.6.1`) is MIT-licensed (Copyright `34736384`), with the full text at `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.  
本ビルドは未署名のため、SmartScreen 警告時は `SHA256SUMS.txt` でハッシュ値を確認してください。同梱の `genshin-fps-unlock`（`3.6.1`）は MIT ライセンス（Copyright `34736384`）に従い、`App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` に原文を収録しています。
