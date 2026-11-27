# HUMAN_TODO — 人間の確認・対応が必要な事項

エージェントが判断できない／してはいけない事項です。対応したら `- [x]` にしてください。

## ストア公開前に必須
- [ ] **アプリ ID の確定**: 仮で `com.kenmro.undeta`（`src/UnDeta.App/UnDeta.App.csproj` の `ApplicationId`）。App Store Connect / Google Play Console で使う ID に合わせる
- [ ] **署名**: iOS（Apple Developer Program、証明書・プロビジョニングプロファイル）、Android（アップロード鍵の作成と安全な保管）。エージェントは行いません
- [ ] **利用規約・プライバシーポリシーの内容確認**（日本語・英語）。エージェントが作成した下書きです。必要に応じて専門家に確認してください
  - 利用規約: 制定日は仮に「2026年11月28日」。公開日に合わせて ja/en の両方を直してください。合意管轄は「運営者の住所地を管轄する地方裁判所」としており、裁判所名を明記するかどうか、損害の上限（通常生ずべき直接の損害に限る）の書き方が適切かを確認してください
  - プライバシーポリシー: 制定日は仮に「2026年11月28日」（ja/en）。OS のバックアップ（iCloud バックアップ・Android の自動バックアップ／端末間移行）に記録が含まれうること、お問い合わせメールのアドレスと内容は返信のためだけに使うこと、復元の直前の記録を端末内に1つ自動保存することを書いています。内容を確認してください
  - ストアにはプライバシーポリシーの公開 URL が必要です。PWA 版の GitHub Pages（`privacy.html`）をネイティブ版の内容に合わせて更新するか、別ページを用意してください
- [ ] **ストアの申告**: App Store の「App のプライバシー」、Google Play の「データセーフティ」（回答案は `docs/store/app-store-privacy.md`〔データの収集なし〕・`docs/store/google-play-data-safety.md`〔収集・共有なし、広告なし〕にあります。内容を確認して Console で申告してください）
  - プライバシーポリシーの URL・サポート URL（App Store は両方必須）は「（要設定）」のまま。公開ページを用意して入れてください
  - 輸出コンプライアンス（ITSAppUsesNonExemptEncryption）・年齢区分・カテゴリ・ターゲットユーザー（大人向けの想定）は人間が判断してください
- [ ] **OS のバックアップの扱い**: 仕様では iCloud バックアップ・Android の自動バックアップを OS の既定のまま（記録が含まれうる）にしています。含めたくない場合は仕様を変更してください
- [ ] ストアの説明文・スクリーンショット・年齢区分の確認（効能表現がないこと）
  - 説明文の下書き: `docs/store/listing.ja.md` / `listing.en.md`（アプリ名・サブタイトル・プロモーション用テキスト・キーワード・簡単な説明・詳しい説明・連絡先。文字数の上限はテストで確認済み）。英語のサブタイトル "Log a poop day with one tap"・キーワードの選び方（"bowel" "toilet" など）を確認してください。ストア用のスクリーンショットは未作成

## 実機での確認
- [ ] iPhone: 記録・修正・取り消し、バックアップの作成（"ファイル"に保存）と復元、PWA 版からの引っ越し
- [ ] 折りたたみ iPhone（iPhone Duo）: 外画面・内画面・開き途中で表示が崩れないこと（キット作成時点で手元のシミュレータに iPhone Duo がありません）
- [ ] iPad: 分割表示・Stage Manager でのサイズ変更
- [ ] Android: 一般的なスマホ、折りたたみ（Galaxy Z Fold / Flip、Pixel Fold など）の開閉・回転・分割表示
- [ ] 英語・日本語の表示（端末の言語、アプリごとの言語設定）
- [ ] 機種変更の流れ（古い端末で ZIP 作成 → iCloud Drive / Google ドライブ / AirDrop → 新しい端末で復元）
- [ ] VoiceOver / TalkBack での操作

## 開発環境
- [ ] Android の折りたたみエミュレータ（AVD）の作成（任意。エージェントがスクリーンショットで確認するため）: 例 `avdmanager create avd -n fold-api36 -k "system-images;android-36;google_apis;arm64-v8a" --device pixel_9_pro_fold`（`avdmanager list device` で折りたたみの端末名を確認）

## 依存パッケージ・開発環境の保守
- [ ] 依存は `Directory.Packages.props` の5パッケージだけ。定期的に `dotnet list package --vulnerable --include-transitive` と `dotnet list package --outdated` を確認し、更新は人間が行う（公開から7日以上たった版を選ぶ。更新後は `dotnet restore --force-evaluate` でロックファイルを作り直す）
- [ ] .NET / MAUI ワークロード / Xcode の更新（MAUI の対応 Xcode バージョンに注意）
- [ ] 効果音・触覚フィードバックは未決定（PWA 版で検討中）。入れる場合は仕様を更新する
- （ヒートマップ表示）iOS シミュレータの操作（スクロール）の許可がなく、ヒートマップ部分の iOS での見た目は未確認。Android では確認済み。シミュレータの操作を許可するか、手元で下までスクロールして確認してください
- （バックアップ画面）iOS シミュレータでタップができず、iOS ではホームの催促の表示まで確認。バックアップ画面（戻るボタン・作成・共有シート・復元・PWA 文字列の読み込み）の iOS での見た目と操作は未確認。Android では確認済み。手元で「Back up」→ 各ボタンを確認してください
- （このアプリについて）iOS シミュレータの操作の許可がなく、「このアプリについて」・規約／ポリシーの表示（WebView）の iOS での見た目と、リンクが Safari／メールで開くことは未確認。Android では確認済み。手元でホームのいちばん下「About this app」から確認してください
- （アクセシビリティ）TalkBack / VoiceOver を有効にした通し操作（ホームの記録・カレンダーの修正・バックアップ）は未実施。説明・見出しは XAML のテストと uiautomator で確認済み。iOS は文字サイズ最大でホーム上部まで目視（下はスクロールできず未確認）
- （多言語）Android のランチャー（Pixel Launcher、API 36）では日本語のアプリ名「うん、出た。」（6文字）が「うん、出た…」と省略される（5文字の「カレンダー」などは収まる）。SPEC のアプリ名どおりにしてあり、長押し・設定では全体が出る。ランチャー用に短い名前（例「うん、出た」）を使うかは人間の判断（`values-ja/strings.xml` と SPEC の変更が必要）。iOS のホーム画面では切れない（`appname-ja-ios.png`）
- （多言語）iOS シミュレータの操作の許可がなく、端末の言語＝日本語での iOS 確認はアプリのホーム上部まで（`l10n-device-ja-home-ios.png`）。カレンダーの下・バックアップ・このアプリについて・規約の日本語表示は Android でのみ確認
- （大画面・回転）iOS シミュレータの回転の許可がなく、iPhone 横向き（低い横向きでのボタン横並び）は Android でのみ確認。iPad Pro 13 縦の2列は確認済み
- （スクリーンショット）シミュレータをコマンドで操作できないため未撮影: iPhone 横向き（左右のセーフエリア・低い横向きのボタン横並び）、iPad 横向き、iPad 分割表示（Split View / Slide Over / Stage Manager）、iPhone Duo の外画面・内画面・半開き。撮影済みは `docs/screenshots/matrix-*.png`（iPhone 縦・iPad 全画面縦・文字サイズ最大、Android 折りたたみの閉じた／開いた〔wm size で模擬〕）。iPad の文字サイズ最大ではカレンダーの ‹ › ボタンが縦長の楕円になり、数字がマスいっぱいになる（切れはない）ので、気になるかを見てください
