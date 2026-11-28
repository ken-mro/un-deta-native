# CLAUDE.md — un-deta native（.NET MAUI）開発ルール

このリポジトリは自律ループ（`loop.sh`）で開発する。毎回フレッシュなセッションで起動されるため、
状態はすべてファイル（PLAN.md / PROGRESS.md / git 履歴）に残すこと。

## 参照するファイル
- `SPEC.md` — 仕様（正）。勝手に変更しない（オーナーが会話で変更を承認し、さらに編集時の承認画面で許可したときだけ変更してよい。`.claude/settings.json` で SPEC.md の編集は毎回確認になっている。自律ループ〈`claude -p`〉では承認できないので変更できない）
- `PLAN.md` — タスク一覧。上から順に未完了を1つ処理する
- `PROGRESS.md` — 作業ログと引き継ぎメモ（毎回追記）
- `HUMAN_TODO.md` — 人間の判断・対応が必要な事項
- `reference/pwa/` — 移植元の PWA 版（ロジック・デザイン・SVG・バックアップ文字列のテストベクタ）。読むだけで、変更しない・アプリに含めない

## 1イテレーションの手順
1. `PROGRESS.md` の末尾と `git log --oneline -10` を読んで状況を把握する
2. `PLAN.md` の最初の未完了タスクを1つだけ選ぶ（大きすぎる場合は PLAN.md 上で分割してから先頭の1つをやる）
3. TDD で進める
   - **Red**: まず失敗するテストを書き、実行して「期待通りの理由で」失敗することを確認する
   - **Green**: テストを通す最小限の実装をする
   - **Refactor**: テストが通った状態を保ったまま整理する
   - ロジック・ViewModel・表示文字列（resx）は `src/UnDeta.Core` に置き、`tests/UnDeta.Core.Tests`（xUnit）でテストする。画面（XAML）やプラットフォーム固有の処理は、判断ロジックを Core に出してテストし、画面側は薄く保つ
   - 画面のタスクは、ビルドが通るだけで完了にしない。可能なら iOS シミュレータ／Android エミュレータで起動してスクリーンショットを撮り、目で確認する（下の「画面の確認」）
   - ドキュメント系タスク（規約・README など）も、可能な限り検証テスト（必須見出しの存在など）を先に書く
4. `bash scripts/verify.sh` を実行し、そのタスクの範囲で関係するテストとビルドがすべて通ることを確認する
5. `PLAN.md` のタスクを `- [x]` にし、`PROGRESS.md` に「やったこと／判断したこと／次の人への申し送り」を3〜5行で追記する
6. `git add -A && git commit` する（メッセージは日本語可、`feat:` `test:` などの接頭辞を付ける）
7. そこで終了する（1イテレーション＝1タスク）

## よく使うコマンド
```bash
dotnet test --project tests/UnDeta.Core.Tests
dotnet build src/UnDeta.App -f net10.0-android
dotnet build src/UnDeta.App -f net10.0-ios        # Apple Silicon ではシミュレータ用（iossimulator-arm64）になる
bash scripts/verify.sh
```
- `-p:RuntimeIdentifier=...` は付けない（ロックファイル `packages.lock.json` が書き換わり、verify.sh の locked-mode 復元が失敗する）
- `dotnet` が見つからないときは `export DOTNET_ROOT="$HOME/.dotnet"; export PATH="$HOME/.dotnet:$PATH"` を前に付ける（verify.sh は自動で設定する）
- Android のビルドには `JAVA_HOME`（JDK 17）と `ANDROID_HOME` が必要（verify.sh は既定の場所を自動で設定する）

## 画面の確認
- iOS: `xcrun simctl boot <端末>` → `dotnet build src/UnDeta.App -f net10.0-ios` → `xcrun simctl install <端末> src/UnDeta.App/bin/Debug/net10.0-ios/iossimulator-arm64/UnDeta.App.app` → `xcrun simctl launch <端末> com.kenmro.undeta` → `xcrun simctl io <端末> screenshot docs/screenshots/<名前>.png`
- Android: エミュレータ（折りたたみ端末の AVD があれば優先）を起動 → `dotnet build src/UnDeta.App -f net10.0-android -t:Install` → `adb shell monkey -p com.kenmro.undeta 1` → `adb exec-out screencap -p > docs/screenshots/<名前>.png`。折りたたみ状態の切り替えはエミュレータの機能（`adb emu fold` / `adb emu unfold`）を使う
- 撮ったスクリーンショットは Read で開いて、崩れ・切れ・重なりがないかを確認し、PROGRESS.md に何を確認したかを書く
- シミュレータ／エミュレータが使えない環境なら、その旨を PROGRESS.md と HUMAN_TODO.md に書いて先に進む（止まらない）

## 禁止事項
- テストを通すためにテストを弱める・削除する・skip する（仕様変更が必要なら HUMAN_TODO.md に書いて止まる）
- `scripts/verify.sh`、`loop.sh`、`.claude/settings.json`、`reference/` の変更。`SPEC.md` はオーナーの承認がある場合を除き変更しない（上の「参照するファイル」を参照）。Bash などで権限設定を迂回して書き換えない
- `git push`、リモート操作、デプロイ、アプリの署名・ストアへのアップロード
- アプリ本体からの外部通信（INTERNET 権限、`HttpClient` 等、リモート画像、Web フォント、解析・クラッシュレポート SDK）
- 効能をうたう表現（日本語・英語とも）。アプリの画面では「医療機器ではありません。診断などを目的としません」程度にとどめ、詳しい文言は規約の HTML に書く

## 依存パッケージとセキュリティ
- パッケージは NuGet（nuget.org のみ）。バージョンは `Directory.Packages.props` で一元管理し、各 csproj では `Version` を書かない。ロックファイル `packages.lock.json` をコミットする
- 依存の追加・更新はループ内では行わない（`dotnet add package` / `dotnet package add` / `dotnet nuget` / `dotnet workload` / `dotnet tool install` は使わない）。必要なら理由を `HUMAN_TODO.md` に書き、自前実装で進められるなら自前実装する。許可リストは verify.sh が検査する
- `nuget.config`（取得元を nuget.org に限定・packageSourceMapping）、`Directory.Build.props`（ロックファイル・NuGetAudit・警告のエラー化）、`Directory.Packages.props`、`global.json` のセキュリティ設定を弱めない・変更しない
- プロジェクト参照の追加などでロックファイルが変わるときは `dotnet restore` で更新してコミットする（パッケージの追加ではないこと）
- アプリ本体:
  - SQL はパラメータ化する。文字列連結で SQL を組み立てない
  - バックアップ ZIP は信頼できない入力として扱う: エントリ名をパスに使わない（Zip Slip）、展開サイズを読みながら制限する（ZIP 爆弾）、想定外のエントリは拒否、ハッシュ・整合性・スキーマ・全行の値を検証してから適用、適用前に自動退避
  - アプリ内 WebView は同梱 HTML だけを表示し、外部 URL への遷移は止めて OS のブラウザで開く（ユーザーがタップしたときだけ）
  - 記録データ（日付・状態）をログ・例外メッセージに出さない
  - `Process.Start`、動的なコード実行（`Assembly.Load`、スクリプト実行）を使わない
- テスト用のコードも安全に書く: 一時ファイルはテストごとの一時ディレクトリに作り、後始末する

## 詰まったとき
- 同じタスクで2回連続失敗したら、原因と試したことを `PROGRESS.md` と `HUMAN_TODO.md` に書き、そのタスクに `（要確認）` を付けて次のタスクへ進む
- 人間の判断が必須（法的判断、アプリ ID、ストア申請など）の項目は、プレースホルダで進めて HUMAN_TODO.md に記録する。止まらない
- ビルド環境（Xcode・Android SDK・JDK・ワークロード）が原因で失敗する場合は、直そうとしてツールを入れたり設定を変えたりせず、HUMAN_TODO.md に書いて止まる
