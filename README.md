# うん、出た。（Un-deta）ネイティブ版

うんちが出た日を1タップで記録する、大人向けの日記アプリです。公開中の PWA 版（https://ken-mro.github.io/un-deta/ ）を .NET MAUI で iOS / Android のネイティブアプリにしたものです。

> 本アプリは記録のためのアプリで、医療機器ではありません。診断などを目的としません。体調に不安があるときは医療機関に相談してください。

## 概要

- 記録するのは「出た」「ちょっと出た」の2つだけ。出たときにうんちのキャラクターのボタンを1タップします（形・量・色などは入れません。「出てない」は記録しません）
- 今日の記録、前回の「出た」から何日たったか、月のカレンダー、直近1年のヒートマップ（GitHub の草のような表示）を見られます
- 記録はすべて端末の中だけに保存されます。インターネットに接続しません
- 画面は日本語と英語（端末の言語に合わせます）。ダークモードは OS の設定に追従します
- 対象 OS: iOS 15 以上、Android 7.0（API 24）以上。iPhone・iPad（分割表示・Stage Manager）・Android の折りたたみ端末・回転に対応
- アプリ名: 日本語「うん、出た。」、英語「Un-deta」。アプリ ID（仮）: `com.kenmro.undeta`

## 使い方

1. **記録する**: ホームの大きな「出た」ボタン、または小さめの「ちょっと出た」ボタンを押します。「すっきり！」の演出が出ます（OS の「視差効果を減らす」／「アニメーションを削除」が有効なら控えめになります）
2. **取り消す**: 今日の記録は「今日の記録を取り消す」で消せます
3. **過去の日を直す**: カレンダーの日付をタップすると、「出た」「ちょっと出た」「記録を消す」を選べます（未来の日は押せません）。‹ › で前後の月へ移動します
4. **見返す**: カレンダーの見出しにその月の「出た N日（ちょっと M日）」、下にはヒートマップが出ます（ヒートマップは見るだけです）
5. **バックアップを作成**: ホームの下の「バックアップ」から「バックアップを作成」を押すと ZIP（`undeta-backup-YYYYMMDD-HHmmss.zip`）ができ、OS の共有画面で保存先を選べます（iOS は「"ファイル"に保存」、Android は Google ドライブやファイルなど）。最後のバックアップから30日たつと、ホームで「バックアップしておく？」とお知らせします
6. **バックアップから復元**: 保存した ZIP を選ぶと、中身（件数・最初と最後の日付）を確認してから「上書き」か「統合」を選べます。復元の直前の記録は端末内に1つ自動で保存されます
7. **PWA 版から引っ越す**: PWA 版の「バックアップ」でコピーした文字列を、バックアップ画面の「Web 版のバックアップの文字列」に貼り付けて読み込めます（アプリ内の表記は「Web 版」。そのあとの流れは復元と同じです）
8. **機種変更**: 古い端末で「バックアップを作成」→ ZIP を新しい端末へ（iCloud Drive／Google ドライブ／AirDrop など）→ 新しい端末のアプリで「バックアップから復元」
9. **このアプリについて**: ホームのいちばん下から、利用規約・プライバシーポリシー（アプリ内でオフライン表示）、問い合わせ（メールアプリが開きます）、バージョンを見られます

## プライバシー方針の要約

- 運営者（ken_mro）は、個人情報や記録データを一切収集しません。記録は端末の中だけに保存されます（SQLite）
- アプリはインターネットに接続しません。Android に `INTERNET` 権限を付けず、ネットワーク API・アナリティクス・クラッシュレポート・広告・Cookie・Web フォント・リモート画像を使いません（`scripts/verify.sh` とユニットテストで確認しています）
- 例外は、利用者が自分でタップしたリンクを OS のブラウザ／メールアプリで開くことだけです
- OS のバックアップ（iCloud バックアップ・Android の自動バックアップ）は OS の既定のままなので、記録が含まれることがあります
- バックアップ ZIP の保存先は利用者自身が選びます。アプリを削除すると、端末内の記録は消えます
- 配信元（App Store / Google Play）が、配信に伴う情報を取得することがあります
- 正本はアプリに同梱している `src/UnDeta.App/Resources/Raw/legal/privacy.ja.html`（英語版 `privacy.en.html`）と、利用規約 `src/UnDeta.App/Resources/Raw/legal/terms.ja.html`（英語版 `terms.en.html`）です
- 問い合わせ先: bacon.dev.6396@gmail.com

## 開発環境

| 必要なもの | 版・備考 |
| --- | --- |
| .NET SDK | 10.0.401（`global.json` で固定。`~/.dotnet` へのユーザーインストールを想定） |
| .NET MAUI ワークロード | `maui`（.NET SDK に合わせた版） |
| Xcode | 27.0（iOS シミュレータ。MAUI が対応する版を使う） |
| JDK | JDK 17（Homebrew の `openjdk@17`） |
| Android SDK | API 36（エミュレータは折りたたみ端末の AVD があると確認に便利） |

ターミナルで次を設定します（`~/.zshrc` に入れておくと楽です。`scripts/verify.sh` は既定の場所を自動で設定します）。

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
export JAVA_HOME="/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home"
export ANDROID_HOME="$HOME/Library/Android/sdk"
export PATH="$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH"
```

### 依存パッケージ

NuGet（nuget.org のみ）の次の5つだけを使います。版は `Directory.Packages.props` で一元管理し、ロックファイル（各プロジェクトの packages.lock.json）をコミットしています。

- Microsoft.Maui.Controls
- Microsoft.Extensions.Logging.Debug（デバッグビルドのみ）
- CommunityToolkit.Mvvm
- Microsoft.Data.Sqlite
- xunit.v3（テストのみ）

ZIP は標準の `System.IO.Compression`、ハッシュは `System.Security.Cryptography` を使います。`nuget.config`（取得元の限定）、`Directory.Build.props`（ロックファイル・NuGetAudit・警告のエラー化）、`Directory.Packages.props`、`global.json` のセキュリティ設定は弱めないでください。依存の追加・更新は人間が判断して行います（`HUMAN_TODO.md`）。

## ビルド・実行・テスト

### 復元とテスト

```bash
dotnet restore --locked-mode
dotnet test --project tests/UnDeta.Core.Tests
```

ロジック・ViewModel・表示文字列は `src/UnDeta.Core` にあり、`tests/UnDeta.Core.Tests`（xUnit v3、Microsoft.Testing.Platform）でテストします。

### ビルド

```bash
dotnet build src/UnDeta.App -f net10.0-android
dotnet build src/UnDeta.App -f net10.0-ios        # Apple Silicon ではシミュレータ用（iossimulator-arm64）
```

ランタイム識別子（RuntimeIdentifier）は指定しないでください。ロックファイルが書き換わり、locked-mode の復元が失敗します。

### 実行（iOS シミュレータ）

```bash
xcrun simctl boot "iPhone 17"
dotnet build src/UnDeta.App -f net10.0-ios
xcrun simctl install booted src/UnDeta.App/bin/Debug/net10.0-ios/iossimulator-arm64/UnDeta.App.app
xcrun simctl launch booted com.kenmro.undeta
```

### 実行（Android エミュレータ）

```bash
emulator -list-avds                                   # 起動する AVD を確認して起動しておく
dotnet build src/UnDeta.App -f net10.0-android -t:Install
adb shell monkey -p com.kenmro.undeta 1
```

折りたたみの状態は、エミュレータの機能（`adb emu fold` / `adb emu unfold`）で切り替えられます。

### まとめて確認

```bash
bash scripts/verify.sh
```

依存の許可リスト・ロックファイル・脆弱性監査、外部通信の禁止、折りたたみ・大画面の設定、英日リソースのキー一致、効能表現の禁止、規約の必須項目、ユニットテスト、Android（Debug / Release）と iOS シミュレータのビルド、`PLAN.md` の残タスクを機械的に判定します。

## プロジェクト構成

```text
.
├── src/
│   ├── UnDeta.Core/          UI に依存しないロジックと ViewModel（net10.0。MAUI を参照しない）
│   │   ├── Backup/           バックアップ ZIP の作成・検証・復元、PWA 版の文字列の読み込み
│   │   ├── Calendar/ Heatmap/ Records/   カレンダー・ヒートマップ・記録のルール
│   │   ├── Layout/           ウィンドウ幅による Compact / Medium / Expanded の判定など
│   │   ├── Storage/          SQLite のリポジトリとスキーマ移行
│   │   ├── Services/         OS 機能のインターフェース（共有・ファイル選択・ダイアログなど）
│   │   ├── ViewModels/       各画面の ViewModel（CommunityToolkit.Mvvm）
│   │   └── Resources/Strings/  表示文字列（AppResources.resx＝英語、AppResources.ja.resx＝日本語）
│   └── UnDeta.App/           MAUI アプリ本体（画面の XAML・プラットフォーム固有処理・DI の組み立て）
│       ├── Platforms/        Android / iOS の設定（AndroidManifest・Info.plist など）
│       ├── Resources/Raw/legal/  利用規約・プライバシーポリシーの HTML（ja / en）
│       └── Services/         Core のインターフェースの MAUI 実装
├── tests/UnDeta.Core.Tests/  xUnit v3 のユニットテスト
├── docs/screenshots/         シミュレータ・エミュレータで撮った確認用のスクリーンショット
├── docs/store/               ストア申請用の下書き（App のプライバシー・データセーフティ・説明文）
├── scripts/verify.sh         完了判定のスクリプト
├── reference/pwa/            移植元の PWA 版（参照のみ。アプリには含めない）
├── SPEC.md                   仕様（正）
├── PLAN.md / PROGRESS.md     開発のタスク一覧と作業ログ
└── HUMAN_TODO.md             人間の確認・対応が必要な事項
```

- 表示文字列は `src/UnDeta.Core/Resources/Strings/AppResources.resx`（英語、既定）と `src/UnDeta.Core/Resources/Strings/AppResources.ja.resx`（日本語）にあります。XAML・C# に直書きしません
- データベースは `FileSystem.AppDataDirectory/undeta.db3`（`records` と `meta` の2テーブル、`PRAGMA user_version` で版を管理）です
- 開発は自律ループ（`loop.sh`）で行っています。手順は `CLAUDE.md`、セットアップは `SETUP.md` を見てください

## ストア公開前のチェックリスト（人間が行うこと）

アプリの署名・ストア申請・公開は人間が行います。エージェントは行いません。詳細と最新の状況は `HUMAN_TODO.md` にあります。

- [ ] アプリ ID を確定する（仮の `com.kenmro.undeta` を、App Store Connect / Google Play Console で使う ID に合わせる。`src/UnDeta.App/UnDeta.App.csproj` の `ApplicationId`）
- [ ] 署名の準備をする（iOS: Apple Developer Program の証明書・プロビジョニングプロファイル、Android: アップロード鍵の作成と安全な保管）
- [ ] 利用規約・プライバシーポリシー（日本語・英語）の内容を確認する。制定日（仮の 2026年11月28日）を公開日に合わせて ja / en の両方で直す。必要なら専門家に確認する
- [ ] プライバシーポリシーとサポートページの公開 URL を用意する（ストアに必要）
- [ ] App Store の「App のプライバシー」を申告する（回答案: `docs/store/app-store-privacy.md`＝データの収集なし）
- [ ] Google Play の「データセーフティ」を申告する（回答案: `docs/store/google-play-data-safety.md`＝収集・共有なし、広告なし）
- [ ] 輸出コンプライアンス・年齢区分・カテゴリ・ターゲットユーザーを決める
- [ ] ストアの説明文を確認する（下書き: `docs/store/listing.ja.md` / `docs/store/listing.en.md`。効能をうたう表現がないこと）
- [ ] ストア用のスクリーンショットを作る（`docs/screenshots/` は確認用で、ストア用ではありません）
- [ ] OS のバックアップ（iCloud バックアップ・Android の自動バックアップ）を既定のままにするかを最終判断する
- [ ] 実機で確認する: iPhone・iPad（分割表示・Stage Manager）・Android のスマホと折りたたみ端末で、記録・修正・取り消し、バックアップの作成と復元、PWA 版からの引っ越し、英語・日本語の表示
- [ ] VoiceOver / TalkBack で主要な操作（記録・カレンダーの修正・バックアップ）ができることを確認する
- [ ] リリースビルドに署名して、各ストアへ提出する
