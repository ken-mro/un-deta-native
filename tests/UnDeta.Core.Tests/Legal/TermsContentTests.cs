using System.Text.RegularExpressions;
using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Legal;

/// <summary>
/// 利用規約（terms.ja.html / terms.en.html）の中身（SPEC「利用規約・プライバシーポリシー」の必須項目）と、
/// インラインのスタイルのみ・ダークモードで読めること。
/// </summary>
public sealed partial class TermsContentTests
{
    private const string JaPath = "src/UnDeta.App/Resources/Raw/legal/terms.ja.html";
    private const string EnPath = "src/UnDeta.App/Resources/Raw/legal/terms.en.html";

    private static string Ja => RepoFiles.ReadText(JaPath);

    private static string En => RepoFiles.ReadText(EnPath);

    [Theory]
    [InlineData("サービス内容")]
    [InlineData("医療機器")]
    [InlineData("免責")]
    [InlineData("禁止事項")]
    [InlineData("規約の変更")]
    [InlineData("準拠法")]
    public void 日本語版_必須の見出しがある(string heading)
    {
        Assert.Contains(Headings(Ja), h => h.Contains(heading, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("記録")]
    [InlineData("医療機器ではありません")]
    [InlineData("診断")]
    [InlineData("治療")]
    [InlineData("医療機関")]
    [InlineData("データの消失")]
    [InlineData("故意又は重大な過失")]
    [InlineData("消費者契約法")]
    [InlineData("日本法")]
    [InlineData("合意管轄")]
    [InlineData("端末の中だけ")]
    public void 日本語版_本文に必須の内容がある(string text)
    {
        Assert.Contains(text, BodyText(Ja), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Service")]
    [InlineData("Medical device")]
    [InlineData("Disclaimer")]
    [InlineData("Prohibited")]
    [InlineData("Changes")]
    [InlineData("Governing law")]
    public void 英語版_必須の見出しがある(string heading)
    {
        Assert.Contains(Headings(En), h => h.Contains(heading, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("not a medical device")]
    [InlineData("diagnos")]
    [InlineData("treatment")]
    [InlineData("medical professional")]
    [InlineData("loss of data")]
    [InlineData("intent or gross negligence")]
    [InlineData("Consumer Contract Act")]
    [InlineData("laws of Japan")]
    [InlineData("jurisdiction")]
    [InlineData("only on your device")]
    public void 英語版_本文に必須の内容がある(string text)
    {
        Assert.Contains(text, BodyText(En), StringComparison.Ordinal);
    }

    [Fact]
    public void 英語版_日本語版が正本と書く()
    {
        Assert.Matches(new Regex("Japanese version (is|shall be) the (official|authoritative|governing) version"), BodyText(En));
    }

    [Fact]
    public void 運営者と問い合わせ先と制定日がある()
    {
        foreach (var (html, established) in new[] { (Ja, "制定日"), (En, "Established") })
        {
            var body = BodyText(html);
            Assert.Contains("ken_mro", body, StringComparison.Ordinal);
            Assert.Contains("mailto:" + ExternalLinks.ContactEmail, html, StringComparison.Ordinal);
            Assert.Contains(established, body, StringComparison.Ordinal);
            Assert.Matches(DateRegex(), body);
        }
    }

    [Fact]
    public void 下書きの印が残っていない()
    {
        Assert.DoesNotContain("準備中", Ja, StringComparison.Ordinal);
        Assert.DoesNotContain("下書き", Ja, StringComparison.Ordinal);
        Assert.DoesNotContain("being prepared", En, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Draft", En, StringComparison.Ordinal);
    }

    [Fact]
    public void インラインのスタイルのみでダークモードに対応する()
    {
        foreach (var html in new[] { Ja, En })
        {
            Assert.Contains("<style>", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<link", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("url(", html, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("name=\"color-scheme\" content=\"light dark\"", html, StringComparison.Ordinal);
            Assert.Contains("@media (prefers-color-scheme: dark)", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void 言語の指定が合っている()
    {
        Assert.Contains("<html lang=\"ja\">", Ja, StringComparison.Ordinal);
        Assert.Contains("<html lang=\"en\">", En, StringComparison.Ordinal);
    }

    [Fact]
    public void 効能をうたう表現がない()
    {
        Assert.DoesNotMatch(new Regex("便秘(を|が)?(改善|解消|治)|健康にな|治る"), BodyText(Ja));
        Assert.DoesNotMatch(
            new Regex("(cure|treat|relieve|improve|prevent)s? (your )?(constipation|bowel|gut)|improve (your )?health|get healthier|better health", RegexOptions.IgnoreCase),
            BodyText(En));
    }

    [Fact]
    public void 日英で見出しの数がそろっている()
    {
        Assert.Equal(Headings(Ja).Count, Headings(En).Count);
        Assert.True(Headings(Ja).Count >= 8);
    }

    private static List<string> Headings(string html) =>
        HeadingRegex().Matches(html).Select(m => TagRegex().Replace(m.Groups[1].Value, string.Empty).Trim()).ToList();

    private static string BodyText(string html)
    {
        var start = html.IndexOf("<body>", StringComparison.Ordinal);
        var body = start >= 0 ? html[start..] : html;
        body = CommentRegex().Replace(body, string.Empty);
        return Regex.Replace(TagRegex().Replace(body, " "), @"\s+", " ");
    }

    [GeneratedRegex("<h[23][^>]*>(.*?)</h[23]>", RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"20\d\d年\d{1,2}月\d{1,2}日|[A-Z][a-z]+ \d{1,2}, 20\d\d")]
    private static partial Regex DateRegex();
}
