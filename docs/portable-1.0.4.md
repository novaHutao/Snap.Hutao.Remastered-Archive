# Snap.Hutao.Remastered-Archive Monochrom Precision Portable Guide (`1.0.4`) / Monochrom 精密単色ポータブル版ガイド

Portable Windows x64 (Native AOT) **Monochrom Precision Edition** built from `release/1.0.4` of `novaHutao/Snap.Hutao.Remastered-Archive` (non-`Latest` parallel release).  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/1.0.4` ブランチからビルドした Windows x64（Native AOT）向け **Monochrom 精密単色版**（`1.0.4`・非 `Latest` 並行配布版）です。

## What's New in `1.0.4` / `1.0.4` の主な更新内容

- **Game Process Priority & Paired FPS Slider / ゲームプロセス優先度と連動スライダー追加**: Added Windows scheduling priority selection (`High` / `Above Normal` / `Normal` / `Below Normal` / `Idle`; OS API only, zero code hooks) and a paired Target FPS slider (`10–240` FPS, default `120`) inside the standalone **FPS Unlocker** tab, with localized tab and setting labels. / 独立フレームレート解除タブに OS スケジューリング API のみを用いるゲームプロセス優先度設定（`高` / `通常以上` / `通常` / `通常以下` / `低`）と目標 FPS 連動スライダーを追加し、タブ表示名も多言語化しました。
- **Multi-Notice v2 Schema, Scheduled Delivery & Offline Cache / 複数お知らせ v2・配信期間・ローカルキャッシュ**: Extended `PublicDataParsers` and `HutaoAsAService` to support flat `notices[]` arrays (`enabled`, `scope`, `severity`, `minVersion`/`maxVersion`, `startTime`/`endTime`/`expiresAt`) alongside legacy `items[]` / `all[]` / single-channel `res/notices.json`, with 2-hour background refresh, non-dismissible `Warning`/`Error` notices, and local `notices-cache.json` fallback. / 従来の `items[]`・`all[]`・単一形式との後方互換を維持したまま、`notices[]` 配列（有効フラグ・対象系統・重要度・バージョン範囲・配信期間）、2 時間ごとのバックグラウンド更新、重要通知の誤非表示防止、`notices-cache.json` オフラインキャッシュを追加しました。
- **Strict `1.0.x` Track Isolation / `1.0.x` 系統の完全分離更新**: `Snap.Hutao.Portable.exe`, `UpdateService`, and `Update-Portable.cmd` resolve releases strictly via release list endpoints (Repo ID `1512115161` + Atom fallback) filtered by Major version (`1.0.x` only). / 起動ランチャー・アプリ内更新確認・`Update-Portable.cmd` のすべてが永久リポジトリ ID `1512115161` と Atom フォールバック経由で `1.0.x` 系統のみを追従します。
- **Inherited `1.0.3` Foundations / `1.0.3` からの継承仕様**: Retains the Monochrom Precision visual system (`DESIGN.md`), WinUI 3 startup `FacadeAnimationHelper` crash fix, standalone MIT [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock) (`3.6.1`), and telemetry-free [`LOKOP10/FufuLauncher.UnlockerIsland-Lite`](https://github.com/LOKOP10/FufuLauncher.UnlockerIsland-Lite) (AGPL-3.0, commit `73123dbe`). / Monochrom 精密単色 UI・起動時クラッシュ修正・独立 `genshin-fps-unlock`・テレメトリ非送信のオープンソース注入基盤をすべて維持しています。

## Quick Start & Help / クイックスタートとヘルプ

- Extract the full archive into a writable folder and launch `Snap.Hutao.Portable.exe` (data stays in `Snap.Hutao.Data`). Existing `1.0.0`–`1.0.3` installations upgrade silently via `Update-Portable.cmd -Silent` (log: `Snap.Hutao.Data\updater.log`). / 完全版アーカイブを書き込み可能なフォルダへ展開して `Snap.Hutao.Portable.exe` を起動してください。既存環境はサイレント自動更新されます。
- Services & FAQ: <https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/blob/main/docs/SERVICES.md>
- Third-Party Licenses: `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt` (MIT) and `App\UnlockerIsland\LICENSE-FufuLauncher.UnlockerIsland-Lite.txt` (AGPL-3.0).