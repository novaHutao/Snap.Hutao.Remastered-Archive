# Snap.Hutao.Remastered-Archive Monochrom Precision Portable Guide (`1.0.3`) / Monochrom 精密单色ポータブル版ガイド

Portable Windows x64 (Native AOT) **Monochrom Precision Edition** built from `release/1.0.3` of `novaHutao/Snap.Hutao.Remastered-Archive` (**Latest**).  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/1.0.3` ブランチからビルドした Windows x64（Native AOT）向け **Monochrom 精密単色版**（`1.0.3`・`Latest`）です。

## Quick Start & `1.0.x` Silent Auto-Update / 基本的な使い方と `1.0.x` サイレント自動更新

- **Fresh Setup / 初回導入**: Extract the full archive to a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored locally in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動します。個人データは `Snap.Hutao.Data` に保存されます。
- **Silent Updates / サイレント自動更新**: `Snap.Hutao.Portable.exe`, `UpdateService`, and `Update-Portable.cmd` follow `1.0.x` releases on `novaHutao/Snap.Hutao.Remastered-Archive` (via GitHub Releases API, Repo ID `1512115161` fallback, and Atom feed fallback) and run hidden in the background via `Update-Portable.cmd -Silent` while preserving `Snap.Hutao.Data`, `BundledMetadata`, and `BundledImages`.

## What's New in `1.0.3` / `1.0.3` の主な変更点

- **Independent GFU Frame-Rate Unlocker Page / 独立したフレームレート解除ページ（注入総スイッチから分離）**:
  - Decoupled the MIT-licensed [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock) (`v3.6.1`) driver completely from the Island injection panel and master toggle (`IsIslandEnabled`).
  - Added a dedicated **帧率解锁** tab in **Launch Game (`LaunchGamePage`)** displaying both GFU settings—**Foreground Target Frame Rate (`10–240 FPS`, default `120`)** and **Background Frame Rate Limit (`10–240 FPS`, default `10`)**—along with an independent live connection indicator (`IsFpsUnlockerConnected`) and live overlay controls.
  - Pure local launch remains the default out-of-the-box (`IsSetTargetFrameRateEnabled = false`, `IsIslandEnabled = false`). Enabling only GFU FPS unlock launches the game locally + attaches `Snap.Hutao.FpsUnlocker.exe` without ever loading `FufuLauncher.UnlockerIsland.dll`.
- **WinUI 3 Startup Freeze & Crash Fix / 起動時フリーズ・クラッシュの修正**:
  - Fixed a fatal WinUI 3 `FacadeAnimationHelper::StartSingleAnimation` (`0xC0000005` null-dereference) crash during startup caused by implicit `ScalarTransition` / `BrushTransition` animations in Monochrom control templates and `MainView` / `GamePackageOperationWindow`, and hardened `MonoThemeManager` UI-thread dispatch and brush updates.
- **Repository-Pushed Multi-Notice Support / リポジトリ配信による複数お知らせ対応**:
  - Upgraded the in-app announcement parser (`res/notices.json` on `main`) to backward-compatibly support `items[]`, `severity`, `minVersion` / `maxVersion`, and `"all"`, paired with automated jsDelivr cache purging.
- **Monochrom Precision Visual Design & Telemetry-Free Open-Source Injection / Monochrom デザイン言語と完全オープンソース注入基盤**:
  - Retains the complete Monochrom Precision Instrument visual system (`DESIGN.md`, Matte Leather Dark / Silver-Chrome Light, Rangefinder bright-line frames, sharp `0px` controls, darkroom wallpaper scrim blending).
  - Retains the telemetry-free [`LOKOP10/FufuLauncher.UnlockerIsland-Lite`](https://github.com/LOKOP10/FufuLauncher.UnlockerIsland-Lite) (AGPL-3.0, pinned commit `73123dbe`) injection backend under the **注入选项** tab with conflict-free GFU coexistence.

## Integrity & Licenses / 署名とライセンス

Binaries are unsigned; verify hashes against `SHA256SUMS.txt` if SmartScreen prompts.
- [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock) (`3.6.1`, MIT License, Copyright `34736384`): `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.
- [`LOKOP10/FufuLauncher.UnlockerIsland-Lite`](https://github.com/LOKOP10/FufuLauncher.UnlockerIsland-Lite) (AGPL-3.0 License, pinned commit `73123dbe`, build patch at `scripts/Patch-FufuUnlockerIsland.ps1`): `App\UnlockerIsland\LICENSE-FufuLauncher.UnlockerIsland-Lite.txt`.
