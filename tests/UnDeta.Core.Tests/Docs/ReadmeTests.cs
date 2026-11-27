using System.Text.Json;
using System.Text.RegularExpressions;
using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Docs;

/// <summary>
/// README.md（日本語）。SPEC「品質」の必須項目（概要、使い方、プライバシー方針の要約、開発環境、
/// ビルド・実行・テスト方法、プロジェクト構成、ストア公開前のチェックリスト）がそろい、
/// 書かれている事実（SDK の版・対象 OS・アプリ ID・依存パッケージ・問い合わせ先・パス・コマンド）が
/// リポジトリの実際と食い違わないことを確かめる。
/// </summary>
public sealed partial class ReadmeTests
{
    private const string ReadmePath = "README.md";

    private static string Readme => RepoFiles.ReadText(ReadmePath);

    private static IReadOnlyList<string> H2Headings =>
        H2Pattern().Matches(Readme).Select(m => m.Groups[1].Value.Trim()).ToList();

    [Fact]
    public void READMEがある()
    {
        Assert.True(File.Exists(RepoFiles.PathOf(ReadmePath)), "README.md がありません");
    }

    [Fact]
    public void 題名はアプリ名()
    {
        var firstLine = Readme.Split('\n')[0].Trim();
        Assert.StartsWith("# ", firstLine);
        Assert.Contains("うん、出た。", firstLine);
        Assert.Contains("Un-deta", Readme);
    }

    [Theory]
    [InlineData("概要")]
    [InlineData("使い方")]
    [InlineData("プライバシー")]
    [InlineData("開発環境")]
    [InlineData("ビルド")]
    [InlineData("実行")]
    [InlineData("テスト")]
    [InlineData("プロジェクト構成")]
    [InlineData("ストア公開前のチェックリスト")]
    public void 必須の見出しがある(string keyword)
    {
        Assert.True(H2Headings.Any(h => h.Contains(keyword, StringComparison.Ordinal)),
            $"README.md に「{keyword}」を含む ## 見出しがありません（見出し: {string.Join(" / ", H2Headings)}）");
    }

    // ---- 概要・使い方 ----

    [Theory]
    [InlineData("出た")]
    [InlineData("ちょっと出た")]
    [InlineData("1タップ")]
    [InlineData("カレンダー")]
    [InlineData("ヒートマップ")]
    [InlineData("バックアップを作成")]
    [InlineData("バックアップから復元")]
    [InlineData("上書き")]
    [InlineData("統合")]
    [InlineData("PWA 版")]
    [InlineData("機種変更")]
    [InlineData("iOS 15")]
    [InlineData("Android 7.0")]
    [InlineData("医療機器ではありません")]
    public void 概要と使い方に必要な内容がある(string text)
    {
        Assert.Contains(text, Readme);
    }

    [Fact]
    public void 効能をうたう表現がない()
    {
        Assert.DoesNotMatch(new Regex("便秘|健康|改善|解消|治る|治療できる|整腸|腸活|デトックス|ダイエット"), Readme);
        Assert.DoesNotMatch(
            new Regex(@"constipation|\bcures?\b|\btreats?\b|relieve|improve|\bhealth(y|ier)?\b|wellness|detox|weight loss|gut health", RegexOptions.IgnoreCase),
            Readme);
    }

    // ---- プライバシー ----

    [Theory]
    [InlineData("端末の中だけ")]
    [InlineData("収集しません")]
    [InlineData("インターネットに接続しません")]
    [InlineData("INTERNET")]
    [InlineData("アナリティクス")]
    [InlineData("OS のバックアップ")]
    [InlineData("src/UnDeta.App/Resources/Raw/legal/privacy.ja.html")]
    [InlineData("src/UnDeta.App/Resources/Raw/legal/terms.ja.html")]
    public void プライバシー方針の要約がある(string text)
    {
        Assert.Contains(text, Readme);
    }

    [Fact]
    public void 問い合わせ先が実装と同じ()
    {
        Assert.Contains(ExternalLinks.ContactEmail, Readme);
        foreach (Match m in EmailPattern().Matches(Readme))
        {
            Assert.Equal(ExternalLinks.ContactEmail, m.Value);
        }

        Assert.Contains("ken_mro", Readme);
    }

    // ---- 開発環境 ----

    [Fact]
    public void SDKの版がglobal_jsonと同じ()
    {
        using var doc = JsonDocument.Parse(RepoFiles.ReadText("global.json"));
        var version = doc.RootElement.GetProperty("sdk").GetProperty("version").GetString();
        Assert.False(string.IsNullOrEmpty(version));
        Assert.Contains(version!, Readme);
    }

    [Theory]
    [InlineData(".NET SDK")]
    [InlineData("maui")]
    [InlineData("Xcode")]
    [InlineData("Android SDK")]
    [InlineData("JDK 17")]
    [InlineData("DOTNET_ROOT")]
    [InlineData("JAVA_HOME")]
    [InlineData("ANDROID_HOME")]
    public void 開発環境に必要なものが書いてある(string text)
    {
        Assert.Contains(text, Readme);
    }

    [Fact]
    public void 依存パッケージがDirectory_Packages_propsと同じ()
    {
        var props = RepoFiles.ReadText("Directory.Packages.props");
        var packages = PackagePattern().Matches(props).Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(packages);
        foreach (var package in packages)
        {
            Assert.Contains(package, Readme);
        }
    }

    [Fact]
    public void 対象OSとアプリIDがcsprojと同じ()
    {
        var csproj = RepoFiles.ReadText("src/UnDeta.App/UnDeta.App.csproj");
        var appId = Regex.Match(csproj, "<ApplicationId>([^<]+)</ApplicationId>").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(appId));
        Assert.Contains(appId, Readme);
        Assert.Contains("15.0</SupportedOSPlatformVersion>", csproj);
        Assert.Contains("24.0</SupportedOSPlatformVersion>", csproj);
        Assert.Contains("API 24", Readme);
    }

    // ---- ビルド・実行・テスト ----

    [Theory]
    [InlineData("dotnet restore --locked-mode")]
    [InlineData("dotnet test --project tests/UnDeta.Core.Tests")]
    [InlineData("dotnet build src/UnDeta.App -f net10.0-android")]
    [InlineData("dotnet build src/UnDeta.App -f net10.0-ios")]
    [InlineData("bash scripts/verify.sh")]
    [InlineData("xcrun simctl install")]
    [InlineData("xcrun simctl launch")]
    [InlineData("-t:Install")]
    public void ビルドと実行とテストのコマンドがある(string command)
    {
        Assert.Contains(command, Readme);
    }

    [Fact]
    public void ロックファイルを書き換えるRuntimeIdentifierの指定を勧めない()
    {
        // 書くなら「付けない」注意としてだけ（コマンド例の中に入れない）
        foreach (var block in CodeBlockPattern().Matches(Readme).Select(m => m.Value))
        {
            Assert.DoesNotContain("RuntimeIdentifier", block);
        }
    }

    [Fact]
    public void 依存の追加コマンドをコマンド例に書かない()
    {
        foreach (var block in CodeBlockPattern().Matches(Readme).Select(m => m.Value))
        {
            Assert.DoesNotMatch(new Regex(@"dotnet (add package|package add|nuget|tool install)"), block);
        }
    }

    // ---- プロジェクト構成 ----

    [Theory]
    [InlineData("src/UnDeta.Core")]
    [InlineData("src/UnDeta.App")]
    [InlineData("tests/UnDeta.Core.Tests")]
    [InlineData("src/UnDeta.Core/Resources/Strings/AppResources.resx")]
    [InlineData("docs/screenshots")]
    [InlineData("docs/store")]
    [InlineData("scripts/verify.sh")]
    [InlineData("SPEC.md")]
    [InlineData("HUMAN_TODO.md")]
    public void プロジェクト構成に主なパスがある(string path)
    {
        Assert.Contains(path, Readme);
    }

    [Fact]
    public void バッククォートで書いたリポジトリ内のパスが実在する()
    {
        var paths = InlineCodePattern().Matches(Readme)
            .Select(m => m.Groups[1].Value.TrimEnd('/'))
            .Where(LooksLikeRepoPath)
            .Distinct()
            .ToList();
        Assert.NotEmpty(paths);
        var missing = paths
            .Where(p => !File.Exists(RepoFiles.PathOf(p)) && !Directory.Exists(RepoFiles.PathOf(p)))
            .ToList();
        Assert.True(missing.Count == 0, "README.md に実在しないパスがあります: " + string.Join(", ", missing));
    }

    // ---- ストア公開前のチェックリスト ----

    [Fact]
    public void チェックリストはチェックボックスの箇条書き()
    {
        var section = Section("ストア公開前のチェックリスト");
        var items = Regex.Matches(section, @"^\s*- \[ \] ", RegexOptions.Multiline).Count;
        Assert.True(items >= 8, $"チェックリストの項目が少なすぎます（{items} 件）");
    }

    [Theory]
    [InlineData("アプリ ID")]
    [InlineData("署名")]
    [InlineData("利用規約")]
    [InlineData("プライバシーポリシー")]
    [InlineData("制定日")]
    [InlineData("公開 URL")]
    [InlineData("App のプライバシー")]
    [InlineData("データセーフティ")]
    [InlineData("docs/store/app-store-privacy.md")]
    [InlineData("docs/store/google-play-data-safety.md")]
    [InlineData("スクリーンショット")]
    [InlineData("実機")]
    [InlineData("VoiceOver")]
    [InlineData("TalkBack")]
    [InlineData("HUMAN_TODO.md")]
    public void チェックリストに人間が行うことがそろっている(string text)
    {
        Assert.Contains(text, Section("ストア公開前のチェックリスト"));
    }

    [Fact]
    public void 署名とストア申請はエージェントが行わないと書いてある()
    {
        Assert.Contains("エージェントは行いません", Section("ストア公開前のチェックリスト"));
    }

    private static string Section(string headingKeyword)
    {
        var text = Readme;
        var matches = H2Pattern().Matches(text).ToList();
        var index = matches.FindIndex(m => m.Groups[1].Value.Contains(headingKeyword, StringComparison.Ordinal));
        Assert.True(index >= 0, $"「{headingKeyword}」の見出しがありません");
        var start = matches[index].Index + matches[index].Length;
        var end = index + 1 < matches.Count ? matches[index + 1].Index : text.Length;
        return text[start..end];
    }

    private static bool LooksLikeRepoPath(string value) =>
        !value.Contains(' ')
        && !value.Contains('<')
        && !value.Contains('*')
        && !value.StartsWith('-')
        && !value.StartsWith('$')
        && !value.StartsWith('~')
        && !value.StartsWith('/')
        && !value.Contains("://")
        && (value.StartsWith("src/", StringComparison.Ordinal)
            || value.StartsWith("tests/", StringComparison.Ordinal)
            || value.StartsWith("docs/", StringComparison.Ordinal)
            || value.StartsWith("scripts/", StringComparison.Ordinal)
            || value.StartsWith("reference/", StringComparison.Ordinal)
            || Regex.IsMatch(value, @"^[A-Za-z_.]+\.(md|json|props|config|slnx|sh)$"));

    [GeneratedRegex(@"^## (.+)$", RegexOptions.Multiline)]
    private static partial Regex H2Pattern();

    [GeneratedRegex(@"[A-Za-z0-9._+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"<PackageVersion Include=""([^""]+)""")]
    private static partial Regex PackagePattern();

    [GeneratedRegex(@"```.*?```", RegexOptions.Singleline)]
    private static partial Regex CodeBlockPattern();

    [GeneratedRegex(@"(?<!`)`([^`\n]+)`(?!`)")]
    private static partial Regex InlineCodePattern();
}
