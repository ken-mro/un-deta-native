using System.Text.RegularExpressions;

namespace UnDeta.Core.Tests.Legal;

/// <summary>規約・ポリシーの同梱 HTML を検査するための小さな道具（見出し・本文・リンクの取り出し）。</summary>
internal static partial class LegalHtml
{
    /// <summary>h2 / h3 の見出しの文字列（タグを除く）。</summary>
    public static List<string> Headings(string html) =>
        HeadingRegex().Matches(html).Select(m => TagRegex().Replace(m.Groups[1].Value, string.Empty).Trim()).ToList();

    /// <summary>body 以降の本文（コメント・タグを除き、空白を1つにまとめる）。</summary>
    public static string BodyText(string html)
    {
        var start = html.IndexOf("<body>", StringComparison.Ordinal);
        var body = start >= 0 ? html[start..] : html;
        body = CommentRegex().Replace(body, string.Empty);
        return Regex.Replace(TagRegex().Replace(body, " "), @"\s+", " ");
    }

    /// <summary>a 要素の href の値。</summary>
    public static List<string> Hrefs(string html) =>
        HrefRegex().Matches(CommentRegex().Replace(html, string.Empty)).Select(m => m.Groups[1].Value).ToList();

    /// <summary>「2026年11月28日」または「November 28, 2026」の形の日付。</summary>
    [GeneratedRegex(@"20\d\d年\d{1,2}月\d{1,2}日|[A-Z][a-z]+ \d{1,2}, 20\d\d")]
    public static partial Regex DateRegex();

    [GeneratedRegex("<h[23][^>]*>(.*?)</h[23]>", RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex("<a\\s[^>]*href=\"([^\"]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex HrefRegex();
}
