# App Store Connect「App のプライバシー」の回答案（下書き）

> これは下書きです。申告・申請は人間が App Store Connect で行います（エージェントは行いません）。
> 回答は実装の事実に合わせています。実装を変えたら、この回答案と `tests/UnDeta.Core.Tests/Store/StoreDraftsTests.cs` も見直してください。

## 前提（実装の事実）

- 記録（日付と「出た」「ちょっと出た」）は端末内の SQLite（`undeta.db3`）にだけ保存し、運営者のサーバーはない
- インターネットに接続しない（ネットワーク API・アナリティクス・クラッシュレポート・広告の SDK を含まない）
- バックアップ ZIP は OS の共有シートで利用者自身が保存先を選ぶ（運営者には届かない）
- 問い合わせは利用者が自分でメールアプリから送る（アプリが自動で送るものはない）
- 外部リンク（Apple / Google のプライバシーポリシー）は利用者がタップしたときだけ OS のブラウザで開く
- `src/UnDeta.App/Platforms/iOS/Resources/PrivacyInfo.xcprivacy` には、収集するデータの種類（NSPrivacyCollectedDataTypes）・トラッキング（NSPrivacyTracking）・トラッキング先のドメインを書いていない。書いてあるのは .NET MAUI が使う「理由の申告が必要な API」（ファイルの日時・起動からの時間・空き容量）だけ

## 回答案

1. Do you or your third-party partners collect data from this app?（あなたまたはサードパーティパートナーは、この App からデータを収集しますか？）
   - **No**（いいえ）
   - これで App Store の製品ページの表示は「データの収集なし」（Data Not Collected）になる
   - Apple の定義では「収集」は端末の外に送って、リアルタイムの処理に必要な時間より長く保持すること。記録は端末の外に出ないため、収集に当たらない
2. トラッキング（App Tracking Transparency）
   - トラッキングはしない。ATT の許可ダイアログ（NSUserTrackingUsageDescription）も不要
3. プライバシーポリシーの URL（必須）
   - https://ken-mro.github.io/un-deta-native/privacy.html（日本語と英語。アプリに同梱した `privacy.ja.html` / `privacy.en.html` と同じ文面。元は `site/`、公開は gh-pages ブランチ）。英語のローカライズには https://ken-mro.github.io/un-deta-native/privacy.html#en でもよい
4. サポート URL（必須）
   - https://ken-mro.github.io/un-deta-native/support.html（問い合わせ先 bacon.dev.6396@gmail.com とよくある質問）

## そのほかの申告の参考

- 輸出コンプライアンス（暗号化）: 独自の暗号化は使わない。使うのは OS 標準の機能だけで、バックアップの整合性の確認に SHA-256（ハッシュ）を使う。Info.plist の ITSAppUsesNonExemptEncryption は人間が判断して設定する
- 年齢区分: 暴力・性的な内容・ギャンブル・ユーザー間のやりとりはない。うんちの記録という題材のため、人間が質問票の回答と表示される区分を確認する
- カテゴリ: 「ライフスタイル」または「ユーティリティ」が候補（人間が決める）
