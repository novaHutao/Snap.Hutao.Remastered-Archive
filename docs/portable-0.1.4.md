# Snap.Hutao.Remastered-Archive `0.1.4` — Portable Guide / ポータブル版ガイド

Portable Windows x64 (Native AOT) primary WinUI 3 release built from `release/0.1.4` of `novaHutao/Snap.Hutao.Remastered-Archive` (non-`Latest` parallel maintenance release).  
`novaHutao/Snap.Hutao.Remastered-Archive` の `release/0.1.4` ブランチからビルドした Windows x64（Native AOT）向け WinUI 3 クラシック系統ポータブル版（`0.1.4`・非 `Latest` 並行配布版）です。

## Highlights / 主な更新内容

- **Standalone FPS Unlocker Tab (`34736384/genshin-fps-unlock` 3.6.1, MIT) / 独立フレームレート解除タブ**: Decoupled FPS unlocking from the Injection master toggle into its own **FPS Unlocker** tab inside **Launch Game** with a paired Target FPS slider and number box (`10–240` FPS, default `120`), background FPS limit / power save toggle (default off, `10` FPS when enabled), OS game process priority selector (`High` / `Above Normal` / `Normal` / `Below Normal` / `Idle`, Windows scheduling API only), and independent live connection banner. / フレームレート解除機能をインジェクション総スイッチから完全分離し、**ゲームを起動**内に独立タブを追加しました（目標 FPS スライダー＋数値入力 `10–240` FPS・既定 `120`、バックグラウンド制限・既定オフ／`10` FPS、OS スケジューリング API のみのゲームプロセス優先度設定、独立接続ステータス表示）。
- **Overlay Independence & Safe Opt-In Default / オーバーレイ独立化と安全な既定値**: In-game Overlay FPS controls now work even with Injection turned off. Fresh profiles and presets default `IsSetTargetFrameRateEnabled` to `false`. / インジェクションをオフにした状態でもオーバーレイから FPS を変更可能になり、新規プロファイル／プリセットではフレームレート解除が既定でオフになります。
- **Multi-Notice Center & Offline Cache / 複数お知らせ配信とローカルキャッシュ**: Supports `notices[]` multi-notice payloads (`enabled`, `scope`, `severity`, `minVersion`/`maxVersion`, `startTime`/`endTime`/`expiresAt`), backward compatibility with legacy single-channel `res/notices.json`, 2-hour background refresh, and local `notices-cache.json` fallback from `novaHutao/Snap.Hutao.Remastered-Archive`. / `novaHutao/Snap.Hutao.Remastered-Archive` の `res/notices.json` について複数お知らせ配列（有効フラグ・対象系統・重要度・バージョン範囲・配信期間）と旧単一形式の両方に対応し、2 時間ごとのバックグラウンド更新および `notices-cache.json` オフラインキャッシュを追加しました。
- **Major-Track Isolated Silent Auto-Update / メジャー系統別の完全分離サイレント更新**: `Snap.Hutao.Portable.exe`, `UpdateService`, and `Update-Portable.cmd` now query track release lists (Repo ID `1512115161` + Atom fallback) filtered strictly by Major version (`0.1.x` only), independent of which release track is flagged as `Latest`. / 起動ランチャー・アプリ内更新確認・`Update-Portable.cmd` がすべて永久リポジトリ ID `1512115161` と Atom フォールバック経由でメジャー系統（`0.1.x` のみ）を厳密に追従します。

## Setup & Upgrade / 導入とアップグレード

1. **Fresh Setup / 初回導入**: Extract the full archive completely into a writable standalone folder and launch `Snap.Hutao.Portable.exe`. User data is stored under `Snap.Hutao.Data`. / 完全版アーカイブを書き込み権限のある独立フォルダへ展開し、`Snap.Hutao.Portable.exe` を起動してください。
2. **Silent Upgrade from `0.1.0`–`0.1.3` / サイレント更新**: Run `Update-Portable.cmd` or launch `Snap.Hutao.Portable.exe`; updates run silently via `Update-Portable.cmd -Silent` (logs: `Snap.Hutao.Data\updater.log`), preserving `Snap.Hutao.Data`, `BundledMetadata`, `BundledImages`, and `App\OfflineContentDelivery`. / 既存環境からは起動時または `Update-Portable.cmd` でサイレント自動更新されます。

## Attribution & Help / ライセンスとヘルプ

- Third-party driver: [`34736384/genshin-fps-unlock`](https://github.com/34736384/genshin-fps-unlock) (`3.6.1`, MIT License, Copyright `34736384`) — `App\FpsUnlocker\LICENSE-genshin-fps-unlock.txt`.
- Services & FAQ: <https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/blob/main/docs/SERVICES.md>