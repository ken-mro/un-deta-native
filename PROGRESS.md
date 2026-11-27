# PROGRESS

各イテレーションの最後に「やったこと／判断したこと／次の人への申し送り」を3〜5行で追記する。

## 2026-11-27 キット作成（人間側）
- スケルトン（UnDeta.slnx、src/UnDeta.Core、src/UnDeta.App、tests/UnDeta.Core.Tests）と NuGet のセキュリティ設定（nuget.config、Directory.Build.props、Directory.Packages.props、packages.lock.json）を用意した
- キット作成時の確認: .NET SDK 10.0.401、maui ワークロード 10.0.110、Xcode 27.0、JDK 17（Homebrew）、Android SDK（API 36）で `dotnet restore --locked-mode`・`dotnet test`・Android / iOS シミュレータのビルドが成功し、iOS シミュレータで仮ページが起動した
- 依存は許可リストの5パッケージだけ（2026-11-27 時点で公開から7日以上・既知の脆弱性なし）
- 次: PLAN.md の 0. から
