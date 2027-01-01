# オンライン機能・データソース・トラブルシューティング

[ポータブル版ガイド](PORTABLE.md) · [最新リリース（`2.0.0`）](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/latest) · [全リリース一覧](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases)

<a id="sources"></a>
## データソース一覧

**深境螺旋 → 公開統計** を開くと、未ログインのまま提供元・期数・サンプル数・キャラクター採用率を確認できます。旧胡桃パスポートおよびクラウド祈願バックアップは終了しているため、PC 移行前には必ずローカルの祈願履歴をエクスポートして保管してください。

| 機能 | 採用データソースとフォールバック |
| :--- | :--- |
| 深境螺旋（全体キャラ・編成） | [YShelper](https://www.yshelper.com/#/pages/rank/rank)（`api.yshelper.com`）の公開集計サンプルを使用します。 |
| 深境螺旋（層別）・幻想シアター・当期祈願アイテム・装備編成 | [Kirara Cloud](https://homa.snapgenshin.cn/doc/index.html)（`homa.snapgenshin.cn`）を優先参照し、取得不可時は [Hutao Extended](https://github.com/SnapHutaoExtended/Snap.Hutao.Extended.Server)（`hutao.dakang233.com`）へフォールバックします。 |
| 公開祈願総計 | [Paimon.moe Wish Tally](https://paimon.moe/wish/tally)（`api.paimon.moe`）を使用します。バナー日程は GitHub の[公開バナー定義](https://github.com/MadeBaruna/paimon-moe/blob/main/src/data/banners.js)（ミラー：[jsDelivr](https://cdn.jsdelivr.net/gh/MadeBaruna/paimon-moe@main/src/data/banners.js)）をテキストとして安全に解析します（スクリプト実行は行いません）。 |
| ゲームデータ・画像・攻略リンク | 同梱オフライン資産を最優先しつつ、`static-hutao.dakang233.com`、個別 PNG フォールバック `htserver.wdg12.work`、およびコミュニティ GitHub メタデータミラーを利用します。 |
| プロジェクトお知らせ | [本リポジトリ `main/announcements/home.json`](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/blob/main/announcements/home.json) から取得します。アカウント情報や Cookie は送信されず、オフライン時は 24 時間以内の有効キャッシュを使用します。 |
| ホーム・カレンダー | miHoYo / HoYoverse 公式ゲームお知らせと月間ログイン報酬、Ennead イベント日程、Yatta 誕生日補完を利用します。 |
| キャラクター・武器百科 | ローカルメタデータ、[原神 BWIKI](https://wiki.biligame.com/ys/) 攻略、およびコミュニティ編成サンプルを併用します。 |
| 壁紙・キャラショーケース | Bing 毎日の画像および HoYoPlay ランチャー壁紙に対応します。公開ショーケース照会は Enka へ直接接続します。 |

クライアントは HTTPS 証明書検証を維持し、提供元のアクセス制御を尊重します。ネットワーク環境によって各エンドポイントの到達性は異なる場合があります。

<a id="abyss"></a>
## 深境螺旋

**公開統計** では [YShelper](https://www.yshelper.com/#/pages/rank/rank) の全体集計を表示します。列ヘッダーで並び替え、キャラクター名でキャラ表と編成表を同時絞り込み、ホバーで出場・所持数および C0–C6 凸分布を確認できます。

| 指標 | 算出基準（単一データソース内） |
| :--- | :--- |
| 使用率 | キャラクター出場数 ÷ 当該キャラクター所持レコード数 |
| 出場率 | キャラクターまたは編成の使用数 ÷ 有効サンプル総数 |
| 所持率 | 当該キャラクター所持レコード数 ÷ 有効サンプル総数 |

**層別統計** は Kirara Cloud を優先照会し、同一期・同一プロバイダーの総覧・使用率・出場率・所持率・凸分布・編成回数を表示します。期数は毎月 16 日 04:00（UTC+8）に切り替わり、サンプル数が 1–29 件の場合は小サンプル注意を表示します。取得済みレポートは 20 分間再利用され、通信失敗時は最大 48 時間以内の同期キャッシュをラベル付きで表示します。

<a id="theater"></a>
## 幻想シアター

毎月 1 日 04:00（UTC+8）に期数が切り替わります。前期表示時は、前月にページを開いた際にローカル保存されたスナップショット（期数・タイムスタンプ一致時のみ有効）を優先表示し、存在しない場合は代替プロバイダーを照会します。

<a id="wishes"></a>
## 祈願履歴

ローカル履歴の有無にかかわらず **祈願履歴 → 公開統計** を利用できます。[Paimon.moe](https://paimon.moe/wish/tally) から参加者数・総祈願数・★5 獲得数・平均／中央値抽数を表示し、前期ボタンで過去 45 日以内に終了した直近バナーと比較できます。当期アイテム内訳はリアルタイム取得のみで表示されます。個人履歴のインポート・更新・エクスポートは独立して動作するため、UIGF バックアップをローカル保管してください。

<a id="accounts"></a>
## アカウントとクラウドサービス

アカウント切替から miHoYo / HoYoverse へサインインし、正しいサーバーとキャラクターを選択してください。旧胡桃パスポート、クラウド祈願バックアップ、戦績アップロード等の終了サービスには互換代替がありません。

<a id="home"></a>
## ホーム

ホーム設定で対象サーバーを選択すると、イベント・ゲーム・千星奇域の公式お知らせが表示されます。カード上部のプロジェクトお知らせバーは `×` で非表示にでき、ゲームお知らせや更新設定には影響しません。週間カードはローカルデータを優先し、未ログイン時のチェックインカードは月間報酬プレビューを表示します。

<a id="launch"></a>
## ゲーム起動

完全版 ZIP をすべて展開し、`Snap.Hutao.Portable.exe` を実行して `YuanShen.exe` または `GenshinImpact.exe` を選択してください。独立フレームレート解除はインジェクション総スイッチをオフのまま利用でき、既定 120 FPS（範囲 10–240 FPS）で動作します。その他の旧オプションには追加コンポーネントやアカウントリスクが伴います。

<a id="achievements"></a>
## アチーブメント管理

インポート前に対象アーカイブを確認し、必ず事前にエクスポートでバックアップを作成してください。旧クラウド同期が利用できなくてもローカルアーカイブは保持されます。

<a id="notes"></a>
## リアルタイムノート

ゲームアカウントを選択し、公式サービス側で戦績公開設定を有効にしてください。更新が止まる場合はキャラクター選択・サインイン状態・公式サービス状況を確認してください。

<a id="characters"></a>
## キャラクター情報

個人データは選択中アカウントに従います。公開 Enka ショーケース照会には UID が必要で、公開設定された情報のみ取得できます。百科ページ自体は未ログインでも閲覧可能です。

<a id="planning"></a>
## 育成計画

百科ページからキャラクターや武器を育成計画へ追加できます。最新アイテムが見当たらない場合はゲームメタデータを更新してください。

<a id="wiki"></a>
## 百科・攻略ガイド

装備リストはまずローカル互換項目を表示し、その上で BWIKI 攻略とコミュニティ編成統計を別出典として表示します。[BWIKI 貢献者](https://wiki.biligame.com/ys/) のコンテンツは [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) で提供されています。

<a id="settings"></a>
## 設定

言語・データフォルダ・管理者権限設定を管理できます。**更新を確認** は GitHub リポジトリ ID `1512115161` を参照し、完全版 ZIP と `SHA256SUMS.txt` が揃った `2.0.x` リリースのみを検知します。通信障害の報告時は画面名・期数・サーバー地域・時刻・キャッシュ表示の有無を記録し、TLS 検証は無効にしないでください。

<a id="updates"></a>
## アップデート

起動時のサイレント自動更新により `2.0.x` 系統内での更新がバックグラウンド実行されます。手動で実行する場合はアプリ終了・`Snap.Hutao.Data` バックアップ後に同フォルダの `Update-Portable.cmd` を実行してください。初回導入時は [Releases](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases) の完全版 ZIP と `SHA256SUMS.txt` を必ず照合してください。

<a id="loopback"></a>
## ローカルループバックとサインイン

公式ログイン画面がローカルコールバックへ戻れない場合は、システムプロキシ・ファイアウォール・WebView2 ランタイムを確認してください。公開の場にログイン URL やトークンを貼り付けないでください。

<a id="terms"></a>
## 利用条件

本ツールはコミュニティ環境で維持されているオープンソースの Windows ツールです。リポジトリ内のコードには [MIT ライセンス](../LICENSE) が適用され、サードパーティサービス・ゲームコンテンツ・同梱コンポーネントはそれぞれの規約に従います。

<a id="privacy"></a>
## プライバシー

公開統計の取得リクエストにはプレイヤー UID・アカウント Cookie・認証トークン・個人戦績を一切含めません。公式アカウント機能や Enka ショーケース照会では選択アカウントまたは指定 UID が使用されます。データフォルダ・クラッシュログ・エクスポートファイルは各自で適切に保護してください。

<a id="feedback"></a>
## フィードバック

アプリ内ヘルプを確認するか、[本リポジトリの Issues / Discussions](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/issues) をご利用ください。報告時は利用バージョンと再現手順を記載し、UID・パスワード・Cookie・トークン・個人パス・私的ログは必ず伏せてください。

<a id="support"></a>
## サポート

[リリース履歴](https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases) から使用中のバージョンを確認できます。本リポジトリでは旧クラウドサービスの有料アクセス販売等は一切行っていません。
