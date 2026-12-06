# ストア公開の手順書（Google Play / App Store）

「うん、出た。」（Un-deta）を Google Play と App Store に公開するまでに、**人間が行う作業**を順番にまとめたものです。
アカウントの作成・署名・アップロード・審査への提出は、本人のアカウントと鍵が必要なため、エージェントは行いません。
説明文・申告の回答案・スクリーンショットなど、事前に用意できるものは「7. 用意済みのもの」にあります。

> 料金・必要な人数・日数などのストアの条件は変わることがあります。各 Console の表示を正としてください。

## 1. アカウントの準備

- **Apple Developer Program**（年会費あり）に登録する
  - 個人で登録すると、App Store の販売元に本人の氏名が表示される。屋号や法人名で出したい場合は組織として登録する（D-U-N-S 番号が必要）
  - EU で配信する場合は、App Store Connect で「トレーダー（事業者）かどうか」の申告が必要。トレーダーなら住所・電話番号などが EU のストアに表示される。EU で配信しない選択もできる
- **Google Play Console**（登録料は一度だけ）に登録する
  - 本人確認（身分証）と、連絡先の確認がある
  - **2023年11月以降に作った個人のアカウント**は、製品版を公開する前に「クローズドテスト（12人以上・14日間以上）」が必要。テストに参加してくれる人を先に集めておく

## 2. 公開ページ（プライバシーポリシー・サポート）

両ストアとも **プライバシーポリシーの公開 URL** が必要です。App Store は **サポート URL** も必要です。

- 内容は、アプリに同梱しているものと同じにする: `src/UnDeta.App/Resources/Raw/legal/privacy.ja.html` / `privacy.en.html`（利用規約は `terms.*.html`）
- このリポジトリの GitHub Pages に置く（PWA 版のサイトとは別に管理する）
  - 元のファイル: `site/`（`index.html`・`privacy.html`・`terms.html`・`support.html`）。プライバシーポリシーと利用規約は、アプリ内の HTML の本文を日本語・英語の順にそのまま載せている（`PublicSiteTests` で一致を確認）
  - アプリ内の文面を直したら `site/` も同じように直す
  - 公開: `site/` の中身だけを `gh-pages` ブランチにして push し、GitHub の「Settings → Pages」で `gh-pages` ブランチの `/ (root)` を選ぶ（下のコマンド）。リポジトリが非公開の場合、GitHub の無料プランでは Pages を使えない
  - URL: プライバシーポリシー https://ken-mro.github.io/un-deta-native/privacy.html、利用規約 https://ken-mro.github.io/un-deta-native/terms.html、サポート https://ken-mro.github.io/un-deta-native/support.html

```bash
git subtree split --prefix site -b gh-pages
```

```bash
git push origin gh-pages
```

- 制定日（今は仮に 2026年11月28日）を公開日に合わせて、アプリ内の HTML と公開ページの両方を直す

## 3. アプリ ID とバージョン

- アプリ ID は今は仮の `com.kenmro.undeta`（`src/UnDeta.App/UnDeta.App.csproj` の `ApplicationId`）
  - **一度ストアに登録すると変えられない**。この ID でよいか決めてから両ストアに登録する。変える場合は csproj を直す
- バージョン（同じ csproj）
  - `ApplicationDisplayVersion`（利用者に見える版。今は `1.0`）
  - `ApplicationVersion`（ビルド番号。今は `1`）。**アップロードのたびに 1 ずつ増やす**（同じ番号は再アップロードできない）

## 4. Android（Google Play）

### 4-1. アップロード鍵を作る（最初の1回）

鍵とパスワードは **リポジトリの外** に置き、コミットしないでください。鍵をなくすと更新版を出せなくなる（Play App Signing ならアップロード鍵の再設定はできる）ので、パスワード管理アプリなどに控えておきます。

```bash
mkdir -p ~/keys && keytool -genkeypair -v -keystore ~/keys/undeta-upload.jks -alias undeta-upload -keyalg RSA -keysize 2048 -validity 10000
```

### 4-2. リリース用の AAB を作る

パスワードはコマンドに直接書かず、環境変数から渡します（シェルの履歴に残さないため）。

```bash
read -s UNDETA_STORE_PASS && export UNDETA_STORE_PASS && export UNDETA_KEY_PASS="$UNDETA_STORE_PASS"
```

```bash
dotnet publish src/UnDeta.App -f net10.0-android -c Release -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=$HOME/keys/undeta-upload.jks -p:AndroidSigningKeyAlias=undeta-upload -p:AndroidSigningStorePass=env:UNDETA_STORE_PASS -p:AndroidSigningKeyPass=env:UNDETA_KEY_PASS
```

- できるファイル: `src/UnDeta.App/bin/Release/net10.0-android/publish/com.kenmro.undeta-Signed.aab`
- 作ったあと `git status` で `packages.lock.json` などが変わっていないか確認する（変わっていたらコミットせずに戻す）

### 4-3. Play Console での作業

1. 「アプリを作成」: アプリ名「うん、出た。」、既定の言語 日本語、アプリ／無料
2. **ストアの掲載情報**（日本語・英語）
   - アプリ名・簡単な説明・詳しい説明: `docs/store/listing.ja.md` / `listing.en.md`
   - アプリのアイコン: `docs/store/graphics/play-icon-512.png`
   - フィーチャーグラフィック: `docs/store/graphics/play-feature-graphic-ja.png` / `play-feature-graphic-en.png`
   - スマートフォンのスクリーンショット: 日本語 `docs/store/screenshots/android-phone-ja/`、英語 `docs/store/screenshots/android-phone-en/`
   - カテゴリ（例: ライフスタイル）、連絡先メール
3. **アプリのコンテンツ**（ポリシーの申告）
   - プライバシーポリシー: 2. で用意した URL
   - 広告: 含まない／アプリのアクセス権: ログインなしですべて使える
   - コンテンツのレーティング: 質問票に答える（暴力・性的表現・ギャンブル・ユーザー間のやりとりはなし）
   - ターゲットユーザー: 大人向け（18歳以上）を想定
   - データセーフティ: `docs/store/google-play-data-safety.md` の回答案（収集・共有なし）
   - 健康に関する機能の申告を求められたら、事実どおりに答える（記録は端末内だけ・医療機器ではない）
4. **テスト**: 内部テストに AAB をアップロードして手元の端末で確認 → クローズドテスト（1. の条件があるアカウントは 12人以上・14日間以上）
5. **製品版**: クローズドテストのあと、製品版のリリースを作って審査に出す。配信する国（まずは日本など）を選ぶ

## 5. iOS（App Store）

### 5-1. 証明書とプロファイル（最初の1回）

1. Apple Developer の「Certificates, Identifiers & Profiles」で、アプリ ID（Bundle ID）`com.kenmro.undeta`（3. で決めたもの）を登録する。追加の機能（Capabilities）は不要
2. **Apple Distribution** 証明書を作り、この Mac のキーチェーンに入れる（Xcode の「Settings → Accounts」でサインインして「Manage Certificates」から作るのが簡単）
3. **App Store** 用のプロビジョニングプロファイルを作り、ダウンロードしてダブルクリックで入れる

### 5-2. リリース用の IPA を作る

端末向けのビルドには `RuntimeIdentifier=ios-arm64` の指定が必要です。この指定で `packages.lock.json` が書き換わるため、**このリポジトリとは別のフォルダに clone したもの**でビルドするか、ビルド後に変更を戻してください（コミットしない）。

**Xcode は 27.1 以降を使う**（iOS 27.0 の SDK でビルドすると、iPhone Duo では右のステータスバーの帯を除いた枠に縮められ、全幅にならない）。`.NET for iOS`（27.0）は Xcode 27.0 向けなので、`UnDeta.App.csproj` で iOS だけ `ValidateXcodeVersion=false` にしてあり、`DEVELOPER_DIR` で新しい Xcode を選んでビルドする。

```bash
export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer   # 27.1 以降の Xcode
dotnet publish src/UnDeta.App -f net10.0-ios -c Release -p:RuntimeIdentifier=ios-arm64 -p:ArchiveOnBuild=true -p:CodesignKey="Apple Distribution: （証明書の名前）" -p:CodesignProvision="（プロファイルの名前）"
```

- できるファイル: `src/UnDeta.App/bin/Release/net10.0-ios/ios-arm64/publish/UnDeta.App.ipa`
- IPA の中の `Info.plist` の `DTSDKName` が `iphoneos27.1` 以降になっていることを確かめる
- 更新版を出すときは `UnDeta.App.csproj` の `ApplicationDisplayVersion`（例 1.0.1）と `ApplicationVersion`（ビルド番号、毎回1つ増やす）を上げる
- アップロードは Mac App Store の **Transporter** アプリに IPA をドラッグするのが簡単

### 5-3. App Store Connect での作業

1. 「マイ App」→「新規 App」: プラットフォーム iOS、名前「うん、出た。」、プライマリ言語 日本語、Bundle ID、SKU（例 `undeta-ios`）
2. **App 情報**: カテゴリ（例: ライフスタイル）、年齢区分の質問票、コンテンツの権利
3. **App のプライバシー**: `docs/store/app-store-privacy.md` の回答案（データの収集なし）。プライバシーポリシーの URL を入れる
4. **価格と配信状況**: 無料、配信する国や地域
5. **バージョンのページ**（日本語・英語）
   - スクリーンショット: 「Media Manager」の必須枠は iPhone 6.1/6.3 インチ（1206×2622）と iPad 13 インチ。日本語 `docs/store/screenshots/ios-6.3-ja/`・`docs/store/screenshots/ipad-13-ja/`、英語 `docs/store/screenshots/ios-6.3-en/`・`docs/store/screenshots/ipad-13-en/`。6.9 インチ（`docs/store/screenshots/ios-6.9-ja`・`docs/store/screenshots/ios-6.9-en`）は任意の「large display」枠に使える
   - プロモーション用テキスト・説明・キーワード・サブタイトル: `docs/store/listing.ja.md` / `listing.en.md`
   - サポート URL（2. で用意したもの）、著作権（例 `2026 ken_mro`）
   - ビルド: Transporter でアップロードしたものを選ぶ
6. **輸出コンプライアンス**: 独自の暗号は使っていない（OS 標準の機能と、バックアップの確認用の SHA-256 ハッシュだけ）。アップロードのたびに聞かれないようにするには、判断したうえで `Info.plist` に `ITSAppUsesNonExemptEncryption` = `false` を足す
7. **TestFlight** で手元の iPhone に入れて確認してから、「審査に提出」
   - 審査メモの例: 「ログインは不要です。記録は端末内だけに保存し、通信は行いません。バックアップはファイル（ZIP）として共有シートから保存します。」

## 6. 審査に出す前の確認

- [ ] `HUMAN_TODO.md` の「ストア公開前に必須」がすべて済んでいる（アプリ ID・利用規約とプライバシーポリシーの内容確認・申告の回答）
- [ ] 実機（iPhone・Android）で、記録・修正・取り消し、バックアップの作成と復元が動く（`HUMAN_TODO.md` の「実機での確認」）
- [ ] 説明文・スクリーンショットに効能をうたう表現がない。アプリ内の「医療機器ではありません」の表示がある
- [ ] Android のランチャーでアプリ名が「うん、出た…」と切れる件を、そのままにするか決めた
- [ ] スクリーンショットはサンプルの記録（2026年1月1日〜11月28日、自動で作ったもの）で撮影している。実際の個人の記録は写っていない
- [ ] バージョン番号（`ApplicationVersion`）を前回のアップロードより大きくした

## 7. 用意済みのもの

| もの | 場所 |
| --- | --- |
| 説明文（日本語・英語） | `docs/store/listing.ja.md` / `docs/store/listing.en.md` |
| App Store「App のプライバシー」の回答案 | `docs/store/app-store-privacy.md` |
| Google Play「データセーフティ」の回答案 | `docs/store/google-play-data-safety.md` |
| iPhone 6.9 インチのスクリーンショット（1320×2868、3枚、日本語・英語） | `docs/store/screenshots/ios-6.9-ja/` / `docs/store/screenshots/ios-6.9-en/` |
| iPhone 6.3 インチのスクリーンショット（1206×2622、3枚、日本語・英語。6.9 インチを縮小し下端を背景色で埋めたもの） | `docs/store/screenshots/ios-6.3-ja/` / `docs/store/screenshots/ios-6.3-en/` |
| iPad 13 インチのスクリーンショット（2064×2752、3枚、日本語・英語） | `docs/store/screenshots/ipad-13-ja/` / `docs/store/screenshots/ipad-13-en/` |
| iPhone Duo のスクリーンショット（閉じた外側の画面 1398×2034・3枚／開いた内側の画面 2853×2007・2枚、日本語・英語） | `docs/store/screenshots/iphone-duo-outer-ja/` / `docs/store/screenshots/iphone-duo-outer-en/` / `docs/store/screenshots/iphone-duo-inner-ja/` / `docs/store/screenshots/iphone-duo-inner-en/` |
| App Store のクリエイティブアセット（プロダクトページのヘッダー 3840×1646〔21:9〕・検索結果 3840×2560〔3:2〕、文字なし・透過なし） | `docs/store/graphics/app-store-header.png` / `docs/store/graphics/app-store-search-results.png` |
| Android スマホのスクリーンショット（1080×2160、3枚、日本語・英語） | `docs/store/screenshots/android-phone-ja/` / `docs/store/screenshots/android-phone-en/` |
| Google Play のアイコン（512×512）・フィーチャーグラフィック（1024×500、日本語・英語） | `docs/store/graphics/` |
| プライバシーマニフェスト（iOS） | `src/UnDeta.App/Platforms/iOS/Resources/PrivacyInfo.xcprivacy` |
| 利用規約・プライバシーポリシー（アプリ内） | `src/UnDeta.App/Resources/Raw/legal/` |

- スクリーンショットは日本語と英語の両方があります。撮り直す場合、表示の言語は iOS は `xcrun simctl launch <端末> com.kenmro.undeta -AppleLanguages "(en)"`、Android は `adb shell cmd locale set-app-locales com.kenmro.undeta --locales en-US` で切り替えられます
- Android のスクリーンショットは、Google Play の「長い辺は短い辺の2倍まで」に合わせて、1080×2400 で撮ったものを 1080×2160 に縮め、左右を背景色で埋めています
- iPhone Duo のスクリーンショットは、シミュレータ（iPhone Duo）で外側の画面（閉じた状態）と内側の画面（開いた状態・2列表示）を撮ったものです。Xcode 27.1 以降でビルドしたもので、アプリは全幅に表示され、右側の時刻と電池はステータスバーがアプリの背景に重なったもの（外側の画面の右上の黒い丸はカメラ）です。サンプルの記録はシミュレータの日付に合わせて日付をずらしています
- ヘッダーと検索結果の画像は、アセットライブラリ（「+」→「Upload Creative Assets」）に上げ、審査を通ってから「プロダクトページ情報」の「Header and Search Results」で選びます。主な絵（キャラクター）は、Apple が示す中央の安全領域（ヘッダーは 1646×661、検索結果は 2168×1030）に収めています
