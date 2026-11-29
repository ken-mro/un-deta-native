using System.Text.RegularExpressions;

namespace UnDeta.Core.Tests.Store;

/// <summary>
/// ストアに載せる公開ページ（site/。GitHub Pages の gh-pages ブランチに置く）。
/// プライバシーポリシーと利用規約は、アプリに同梱した文面（日本語・英語）をそのまま載せていること、
/// サポートページに問い合わせ先があること、外部のスクリプト・画像・フォントを読み込まないことを確かめる。
/// </summary>
public sealed partial class PublicSiteTests
{
    private const string Email = "bacon.dev.6396@gmail.com";

    [GeneratedRegex("<body>(.*)</body>", RegexOptions.Singleline)]
    private static partial Regex BodyRegex();

    private static string Body(string path)
    {
        var m = BodyRegex().Match(RepoFiles.ReadText(path).ReplaceLineEndings("\n"));
        Assert.True(m.Success, $"{path} に <body> がありません");
        return m.Groups[1].Value.Trim();
    }

    [Theory]
    [InlineData("site/privacy.html", "privacy")]
    [InlineData("site/terms.html", "terms")]
    public void 公開ページはアプリ内の文面を日本語と英語の両方そのまま載せている(string page, string name)
    {
        var text = RepoFiles.ReadText(page).ReplaceLineEndings("\n");
        foreach (var lang in new[] { "ja", "en" })
        {
            Assert.Contains(Body($"src/UnDeta.App/Resources/Raw/legal/{name}.{lang}.html"), text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void サポートページに問い合わせ先がある()
    {
        var text = RepoFiles.ReadText("site/support.html");
        Assert.Contains($"mailto:{Email}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void トップページから各ページへ行ける()
    {
        var text = RepoFiles.ReadText("site/index.html");
        foreach (var page in new[] { "privacy.html", "terms.html", "support.html" })
        {
            Assert.Contains($"href=\"{page}\"", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("site/index.html")]
    [InlineData("site/privacy.html")]
    [InlineData("site/terms.html")]
    [InlineData("site/support.html")]
    public void 公開ページは外部の資源を読み込まない(string page)
    {
        var text = RepoFiles.ReadText(page);
        Assert.Contains("<meta charset=\"utf-8\">", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@import", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 手順書とストアの回答案に公開ページのURLが書いてある()
    {
        foreach (var doc in new[] { "docs/store/publishing-guide.md", "docs/store/app-store-privacy.md", "docs/store/google-play-data-safety.md" })
        {
            var text = RepoFiles.ReadText(doc);
            Assert.Contains("https://ken-mro.github.io/un-deta-native/privacy.html", text, StringComparison.Ordinal);
            Assert.DoesNotContain("（要設定）公開 URL がまだない", text, StringComparison.Ordinal);
        }
    }
}
