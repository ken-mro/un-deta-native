#!/usr/bin/env bash
# 機械的な完了判定。ループはこのスクリプトの成否で終了を判断する。
# エージェントはこのファイルを変更してはいけない。
set -u
cd "$(dirname "$0")/.."

# --- ツールの場所（~/.dotnet にユーザーインストールした .NET、Homebrew の JDK 17、既定の Android SDK）
if [ -d "$HOME/.dotnet" ]; then
  export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
  export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
fi
if [ -z "${JAVA_HOME:-}" ] && [ -d /opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home ]; then
  export JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home
fi
if [ -z "${ANDROID_HOME:-}" ] && [ -d "$HOME/Library/Android/sdk" ]; then
  export ANDROID_HOME="$HOME/Library/Android/sdk"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

fail=0
step() { echo; echo "== $1"; }
ng()   { echo "NG: $1"; fail=1; }

APP=src/UnDeta.App
CORE=src/UnDeta.Core
TESTS=tests/UnDeta.Core.Tests
LEGAL=$APP/Resources/Raw/legal
STR=$CORE/Resources/Strings
MANIFEST=$APP/Platforms/Android/AndroidManifest.xml
ACTIVITY=$APP/Platforms/Android/MainActivity.cs
PLIST=$APP/Platforms/iOS/Info.plist

# ビルド生成物（bin / obj）を除いた src 配下のファイル一覧
srcfiles() { find src -type f \( "$@" \) -not -path '*/obj/*' -not -path '*/bin/*' -print0; }
lockhash() { find . -name packages.lock.json -not -path './.git/*' -print0 | sort -z | xargs -0 shasum 2>/dev/null; }

step "必須ファイル"
for f in UnDeta.slnx global.json nuget.config Directory.Build.props Directory.Packages.props \
         README.md HUMAN_TODO.md \
         $APP/UnDeta.App.csproj $CORE/UnDeta.Core.csproj $TESTS/UnDeta.Core.Tests.csproj \
         $MANIFEST $ACTIVITY $PLIST \
         $STR/AppResources.resx $STR/AppResources.ja.resx \
         $LEGAL/terms.ja.html $LEGAL/terms.en.html $LEGAL/privacy.ja.html $LEGAL/privacy.en.html \
         $APP/Platforms/iOS/Resources/en.lproj/InfoPlist.strings $APP/Platforms/iOS/Resources/ja.lproj/InfoPlist.strings \
         $APP/Platforms/Android/Resources/values/strings.xml $APP/Platforms/Android/Resources/values-ja/strings.xml \
         $APP/Platforms/Android/Resources/xml/locales_config.xml; do
  [ -f "$f" ] || ng "$f がありません"
done
ls $TESTS/*.cs >/dev/null 2>&1 || ng "$TESTS にテストがありません"

step "テストの skip 禁止"
if grep -rnE 'Skip *=|Assert\.Skip|SkipWhen|SkipUnless|Explicit *= *true' "$TESTS" --include='*.cs' 2>/dev/null; then
  ng "skip / Explicit が含まれています"
fi

step "依存パッケージのセキュリティ設定"
grep -q '<clear />' nuget.config || ng "nuget.config の packageSources に <clear /> がありません"
if grep -oE 'value="https?://[^"]+"' nuget.config | grep -v 'https://api.nuget.org/v3/index.json'; then
  ng "nuget.config に nuget.org 以外の取得元があります"
fi
grep -q '<packageSourceMapping>' nuget.config || ng "nuget.config に packageSourceMapping がありません"
grep -qE '<ManagePackageVersionsCentrally>true' Directory.Packages.props || ng "Central Package Management が無効です"
for kw in '<RestorePackagesWithLockFile>true' '<NuGetAudit>true' '<NuGetAuditMode>all'; do
  grep -q "$kw" Directory.Build.props || ng "Directory.Build.props に $kw がありません"
done
# 許可リスト以外のパッケージを使わない（追加・更新は人間が行う）
ALLOWED="Microsoft.Maui.Controls Microsoft.Extensions.Logging.Debug CommunityToolkit.Mvvm Microsoft.Data.Sqlite xunit.v3"
for p in $(grep -oE '<PackageVersion Include="[^"]+"' Directory.Packages.props | sed -E 's/.*Include="([^"]+)"/\1/'); do
  case " $ALLOWED " in *" $p "*) ;; *) ng "許可されていないパッケージ: $p" ;; esac
done
if grep -rnE '<PackageReference[^>]*(Version|VersionOverride)=' --include='*.csproj' --include='*.props' --include='*.targets' src tests 2>/dev/null; then
  ng "csproj でバージョンを指定しています（Directory.Packages.props で一元管理する）"
fi
for proj in $APP $CORE $TESTS; do
  [ -f "$proj/packages.lock.json" ] || ng "$proj/packages.lock.json がありません"
done
if find . -name 'packages.config' -not -path './.git/*' | grep -q .; then ng "packages.config は使いません"; fi
dotnet restore UnDeta.slnx --locked-mode || ng "ロックファイルと一致しません（dotnet restore --locked-mode 失敗）"
vuln=$(dotnet list UnDeta.slnx package --vulnerable --include-transitive 2>&1)
echo "$vuln" | tail -n 5
if echo "$vuln" | grep -qiE 'has the following vulnerable packages|error'; then
  ng "脆弱性のある依存があるか、確認に失敗しました"
fi

step "外部通信の禁止"
if grep -nE 'android\.permission\.INTERNET' "$MANIFEST"; then ng "INTERNET 権限があります"; fi
if srcfiles -name '*.cs' | xargs -0 grep -nE '\b(HttpClient|HttpWebRequest|WebClient|TcpClient|UdpClient|ClientWebSocket|WebSocket|System\.Net\.Http|System\.Net\.Sockets)\b'; then
  ng "ネットワーク API を使っています"
fi
if srcfiles -name '*.cs' -o -name '*.xaml' | xargs -0 grep -nE 'https?://' | grep -vE 'schemas\.microsoft\.com|schemas\.android\.com|www\.apple\.com/DTDs|winfx/2009/xaml'; then
  ng "コード・XAML に http(s) の URL があります（外部リンクは規約・ポリシーの HTML 内の <a href> だけ）"
fi
if grep -nE "(src|srcset)=[\"']?https?:|<link[^>]*https?:|@import|url\([\"']?https?:|<script[^>]+src=|<iframe" $LEGAL/*.html 2>/dev/null; then
  ng "規約・ポリシーの HTML が外部リソースを読み込んでいます"
fi
if grep -nE 'NSAppTransportSecurity|NSAllowsArbitraryLoads' "$PLIST"; then ng "ATS の例外設定があります"; fi
if srcfiles -name '*.cs' | xargs -0 grep -nE '\bProcess\.Start\b|CSharpScript|Assembly\.Load(From|File)?\('; then
  ng "動的なコード実行・外部プロセス起動があります"
fi

step "折りたたみ端末・大画面・回転"
cfg=$(grep -E 'ConfigurationChanges' "$ACTIVITY" || true)
for c in ScreenSize SmallestScreenSize ScreenLayout Orientation UiMode Density; do
  echo "$cfg" | grep -qE "ConfigChanges\.$c\b" || ng "MainActivity の ConfigurationChanges に $c がありません"
done
if grep -rniE 'ResizeableActivity *= *false|resizeableActivity="false"' $APP/Platforms/Android; then ng "ResizeableActivity を false にしています"; fi
if grep -rnE 'ScreenOrientation *=|screenOrientation=' $APP/Platforms/Android; then ng "画面の向きを固定しています"; fi
if grep -n 'UIRequiresFullScreen' "$PLIST"; then ng "UIRequiresFullScreen は使いません"; fi
for o in UIInterfaceOrientationPortrait UIInterfaceOrientationLandscapeLeft UIInterfaceOrientationLandscapeRight UIInterfaceOrientationPortraitUpsideDown; do
  grep -q "$o" "$PLIST" || ng "Info.plist に $o がありません"
done

step "多言語（英語・日本語）"
keys() { grep -oE '<data name="[^"]+"' "$1" | sed -E 's/<data name="([^"]+)"/\1/' | sort; }
if [ -f $STR/AppResources.resx ] && [ -f $STR/AppResources.ja.resx ]; then
  if ! diff <(keys $STR/AppResources.resx) <(keys $STR/AppResources.ja.resx); then
    ng "英語と日本語の resx のキーが一致しません"
  fi
  n=$(keys $STR/AppResources.resx | wc -l | tr -d ' ')
  [ "$n" -ge 30 ] || ng "resx の文字列が少なすぎます（$n 件。表示文字列はすべて resx に置く）"
fi
grep -q 'CFBundleLocalizations' "$PLIST" || ng "Info.plist に CFBundleLocalizations がありません"
for l in en ja; do
  grep -A6 'CFBundleLocalizations' "$PLIST" | grep -q "<string>$l</string>" || ng "CFBundleLocalizations に $l がありません"
done
grep -q 'localeConfig' "$MANIFEST" || ng "AndroidManifest に android:localeConfig がありません"
# XML コメントを除いて、日本語（ひらがな・カタカナ・漢字）が残っていないか
xaml_ja=$(srcfiles -name '*.xaml' | xargs -0 perl -CSD -0777 -ne 's/<!--.*?-->//gs; print "$ARGV\n" if /[\x{3040}-\x{30FF}\x{4E00}-\x{9FFF}]/' 2>/dev/null)
if [ -n "$xaml_ja" ]; then echo "$xaml_ja"; ng "XAML に日本語を直書きしています（resx に置く）"; fi

step "効能表現の禁止"
claims=$(srcfiles -name '*.resx' -o -name '*.xaml' -o -name '*.cs' -o -name '*.xml' -o -name '*.strings' | xargs -0 grep -nE '便秘(を|が)?(改善|解消|治)|健康にな|治療|治る' 2>/dev/null)
claims_en=$(srcfiles -name '*.resx' -o -name '*.xaml' -o -name '*.cs' -o -name '*.xml' -o -name '*.strings' | xargs -0 grep -niE '(cure|treat|relieve|improve|prevent)s? (your )?(constipation|bowel|gut)|improve (your )?health|get healthier|better health|healthier you' 2>/dev/null)
if [ -n "$claims$claims_en" ]; then echo "$claims"; echo "$claims_en"; ng "効能をうたう表現があります"; fi

step "規約・ポリシーの必須項目"
for kw in "医療機器" "免責" "禁止事項" "準拠法" "ken_mro"; do
  grep -q "$kw" $LEGAL/terms.ja.html 2>/dev/null || ng "terms.ja.html に「$kw」がありません"
done
for kw in "収集" "端末" "App Store" "Google Play" "問い合わせ" "bacon.dev.6396@gmail.com"; do
  grep -q "$kw" $LEGAL/privacy.ja.html 2>/dev/null || ng "privacy.ja.html に「$kw」がありません"
done
for kw in "medical device" "disclaimer" "prohibited" "governing law" "ken_mro"; do
  grep -qi "$kw" $LEGAL/terms.en.html 2>/dev/null || ng "terms.en.html に「$kw」がありません"
done
for kw in "collect" "device" "App Store" "Google Play" "contact" "bacon.dev.6396@gmail.com"; do
  grep -qi "$kw" $LEGAL/privacy.en.html 2>/dev/null || ng "privacy.en.html に「$kw」がありません"
done

locks_before=$(lockhash)

step "ユニットテスト"
dotnet test --project $TESTS || ng "ユニットテスト失敗"

step "アプリのビルド（Android Debug / Android Release / iOS シミュレータ）"
dotnet build $APP -f net10.0-android -c Debug || ng "Android（Debug）のビルド失敗"
dotnet build $APP -f net10.0-android -c Release || ng "Android（Release、トリミングあり）のビルド失敗"
dotnet build $APP -f net10.0-ios -c Debug || ng "iOS シミュレータのビルド失敗"
[ "$locks_before" = "$(lockhash)" ] || ng "テスト・ビルド中に packages.lock.json が変わりました（RuntimeIdentifier の指定などでロックファイルを変えない）"

step "PLAN の残タスク"
if grep -nE '^\s*- \[ \]' PLAN.md; then
  ng "PLAN.md に未完了タスクがあります"
fi

echo
if [ $fail -eq 0 ]; then echo "VERIFY: PASS"; exit 0; else echo "VERIFY: FAIL"; exit 1; fi
