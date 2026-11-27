# PROGRESS

各イテレーションの最後に「やったこと／判断したこと／次の人への申し送り」を3〜5行で追記する。

## 2026-11-27 キット作成（人間側）
- スケルトン（UnDeta.slnx、src/UnDeta.Core、src/UnDeta.App、tests/UnDeta.Core.Tests）と NuGet のセキュリティ設定（nuget.config、Directory.Build.props、Directory.Packages.props、packages.lock.json）を用意した
- キット作成時の確認: .NET SDK 10.0.401、maui ワークロード 10.0.110、Xcode 27.0、JDK 17（Homebrew）、Android SDK（API 36）で `dotnet restore --locked-mode`・`dotnet test`・Android / iOS シミュレータのビルドが成功し、iOS シミュレータで仮ページが起動した
- 依存は許可リストの5パッケージだけ（2026-11-27 時点で公開から7日以上・既知の脆弱性なし）
- 次: PLAN.md の 0. から

## 2026-11-27 0. スケルトンの確認
- やったこと: `dotnet restore --locked-mode`・`dotnet test --project tests/UnDeta.Core.Tests`（1件成功）・Android（net10.0-android）・iOS シミュレータ（net10.0-ios）のビルドがすべて成功。前後で packages.lock.json のハッシュが変わらないことを確認
- 環境: .NET SDK 10.0.401、maui ワークロード 10.0.110/10.0.100（maccatalyst 27.0.10722）、Xcode 27.0（27A266a）、OpenJDK 17.0.21（Homebrew `/opt/homebrew/opt/openjdk@17`）、Android SDK platform android-36
- verify.sh: 依存パッケージ・外部通信・ユニットテスト・アプリのビルド（Android Debug / Release / iOS）の各セクションは NG なし。NG は後続タスクで作るファイル（README、resx、規約 HTML、多言語設定）と PLAN の残タスクのみ
- 申し送り: `/usr/libexec/java_home -v 17` では JDK が見つからないため、手動ビルド時は `JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home` を指定する（verify.sh は自動設定）。次は `IClock`

## 2026-11-27 0. 時計の抽象（IClock）
- やったこと: `src/UnDeta.Core/Time/` に `IClock`（`Now`: ローカルのオフセット付き現在時刻、`Today`: ローカル日付）、`SystemClock`（`TimeProvider` を注入可、既定は `TimeProvider.System`）、テスト用の `FixedClock`（`Set` / `Advance` / `At(DateOnly)`）を追加。テスト7件（日付跨ぎ・うるう日・UTC との日付ずれ）
- 判断: 追加パッケージ（FakeTimeProvider）は使えないため、BCL の `TimeProvider` を受ける形にした。`Today` は `Now` のローカル日付から求める
- 申し送り: ViewModel には `IClock` をコンストラクタで注入する。MauiProgram では `SystemClock` をシングルトン登録する予定。次は日付ユーティリティ
