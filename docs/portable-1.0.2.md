# Snap.Hutao.Remastered-Archive Monochrom Precision Portable Guide (`1.0.2`) / Monochrom 精密单色ポータブル版ガイド

Portable Windows x64 (Native AOT) **Monochrom Precision Edition** built from `release/1.0.2` of `novaHutao/Snap.Hutao.Remastered-Archive` (published in parallel alongside the classic `0.1.x` WinUI 3 edition; intentionally **NOT** marked as `Latest`).  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/1.0.2` ブランチからビルドした Windows x64（Native AOT）向け **Monochrom 精密単色版**（`1.0.2`・非 `Latest` 並行配布版）です。

## Quick Start & Isolated `1.0.x` Silent Auto-Update / 基本的な使い方と `1.0.x` 独立サイレント更新

- **Fresh Setup / 初回導入**: Extract the full archive to a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored locally in `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動します。個人データは `Snap.Hutao.Data` に保存されます。
- **Isolated `1.0.x` Silent Updates / `1.0.x` 系統専用のサイレント自動更新**: `Snap.Hutao.Portable.exe`, `UpdateService`, and `Update-Portable.cmd` strictly follow `1.0.x` releases on `novaHutao/Snap.Hutao.Remastered-Archive` (via GitHub Releases API, Repo ID `1512115161` fallback, and Atom feed fallback) and never downgrade to the classic `0.1.x` track unless `-Channel primary` is explicitly specified. Updates run hidden in the background via `Update-Portable.cmd -Silent` while preserving `Snap.Hutao.Data`, `BundledMetadata`, and `BundledImages`. / `1.0.x` 系統の更新のみを追従し、原版（`0.1.x`）へ誤移行しません。確認ダイアログやコンソール画面を出さずにバックグラウンドで自動更新します。

## What's New in `1.0.2` / `1.0.2` の主な変更点

- **Complete Monochrom Precision Visual Overhaul / Monochrom 精密単色インターフェースへの全面刷新**:
  - Replaced the previous Material Design 3 visual interface completely (removing capsule/pill buttons, rounded card shadows, dynamic rainbow color seeds, and tinted surfaces) with a precision monochrome optical-instrument aesthetic defined in `DESIGN.md`.
  - **Chassis Hierarchy**: Glossy black-paint Top Plate (`#1A1A1A -> #101010`) separated by a `1px` specular chamfer (`#3A3A38`) and `1px` black seam (`#000000`) from a tactile micro-grained matte leather body (`#0B0B0B`), with a faithful Silver-Chrome Light variant (`#F2F1EC` / `#EAE8E1`) when Light theme is selected.
  - **Signature Controls & Framing**: Rangefinder bright-line `L`-corner frames (`18px`, `1px` warm-white `#ECEBE6` brackets), optical front-lens ring emblem with anti-reflective coating (`#3B2C6B -> #1D4A3E`) on Passport, sharp `0px` `1px`-outlined rectangular buttons & mechanical switches, hairline `1px` `#262626` technical dividers, `Light`-weight `MiSans` titles paired with condensed `Bahnschrift` / `Cascadia Mono` tabular numerals, and strictly **one** `#E3061A` crimson identity dot per screen on the masthead anchor.
  - **Body Finish & Darkroom Wallpaper Blend**: Offers three monochrome body finish presets (`Matte Leather`, `Graphite Body`, `Carbon Noir`) plus darkroom wallpaper scrim blending with WCAG AA >= 4.5:1 verified contrast.
- **Full Functional & Open-Source Injection Parity from `1.0.1` / `1.0.1` のオープンソース注入基盤と全機能を完全継承**:
  - **Pure Local Launch**: Unchanged `ShellExecute("runas")` local launch when injection is off.
  - **Standalone GFU FPS Driver (`34736384/genshin-fps-unlock` v3.6.1, MIT)**: Unchanged standalone FPS unlocking (`120` FPS default, `10–240` FPS foreground/background).
  - **Telemetry-Free Open-Source Injection (`LOKOP10/FufuLauncher.UnlockerIsland-Lite`, AGPL-3.0)**: Carries over the complete `App\UnlockerIsland\` adapter + `Snap.Hutao.IslandLauncher.exe` + `config.ini` live hot-reload + GFU coexistence patches without alteration.

## Integrity & Licenses / 署名とライセンス

Binaries are unsigned; verify hashes against `SHA256SUMS.txt` if SmartScreen prompts.
- [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock) (`3.6.1`, MIT License, Copyright `34736384`): `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.
- [`LOKOP10/FufuLauncher.UnlockerIsland-Lite`](https://github.com/LOKOP10/FufuLauncher.UnlockerIsland-Lite) (AGPL-3.0 License, pinned commit `73123dbe`, build patch at `scripts/Patch-FufuUnlockerIsland.ps1`): `App\UnlockerIsland\LICENSE-FufuLauncher.UnlockerIsland-Lite.txt`.
