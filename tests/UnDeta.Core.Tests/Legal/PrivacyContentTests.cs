using System.Text.RegularExpressions;
using UnDeta.Core.Services;
using static UnDeta.Core.Tests.Legal.LegalHtml;

namespace UnDeta.Core.Tests.Legal;

/// <summary>
/// プライバシーポリシー（privacy.ja.html / privacy.en.html）の中身（SPEC「利用規約・プライバシーポリシー」の必須項目:
/// 収集しないこと・端末内のみ・アナリティクス／Cookie／外部送信なし・配信元・OS のバックアップ・バックアップ ZIP・
/// 端末変更／アプリ削除・問い合わせ・改定）と、インラインのスタイルのみ・ダークモードで読めること。
/// </summary>
public sealed class PrivacyContentTests
{
    private const string JaPath = "src/UnDeta.App/Resources/Raw/legal/privacy.ja.html";
    private const string EnPath = "src/UnDeta.App/Resources/Raw/legal/privacy.en.html";

    /// <summary>配信元のプライバシーポリシー（SPEC: 各社のプライバシーポリシーへのリンク）。</summary>
    private const string ApplePrivacyUrl = "https://www.apple.com/legal/privacy/";
    private const string GooglePrivacyUrl = "https://policies.google.com/privacy";

    private static string Ja => RepoFiles.ReadText(JaPath);

    private static string En => RepoFiles.ReadText(EnPath);

    [Theory]
    [InlineData("収集")]
    [InlineData("保存場所")]
    [InlineData("外部送信")]
    [InlineData("配信元")]
    [InlineData("OS のバックアップ")]
    [InlineData("バックアップファイル")]
    [InlineData("端末の変更")]
    [InlineData("お問い合わせ")]
    [InlineData("改定")]
    public void 日本語版_必須の見出しがある(string heading)
    {
        Assert.Contains(Headings(Ja), h => h.Contains(heading, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("一切収集しません")]
    [InlineData("記録データ")]
    [InlineData("端末の中だけ")]
    [InlineData("アナリティクス")]
    [InlineData("Cookie")]
    [InlineData("インターネット")]
    [InlineData("App Store")]
    [InlineData("Google Play")]
    [InlineData("iCloud バックアップ")]
    [InlineData("自動バックアップ")]
    [InlineData("保存先")]
    [InlineData("利用者自身")]
    [InlineData("アプリを削除")]
    [InlineData("新しい端末")]
    [InlineData("返信")]
    public void 日本語版_本文に必須の内容がある(string text)
    {
        Assert.Contains(text, BodyText(Ja), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("collect")]
    [InlineData("Where your records are stored")]
    [InlineData("Analytics")]
    [InlineData("App Store")]
    [InlineData("OS backups")]
    [InlineData("Backup files")]
    [InlineData("Changing devices")]
    [InlineData("Contact")]
    [InlineData("Changes")]
    public void 英語版_必須の見出しがある(string heading)
    {
        Assert.Contains(Headings(En), h => h.Contains(heading, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("does not collect any")]
    [InlineData("records")]
    [InlineData("only on your device")]
    [InlineData("analytics")]
    [InlineData("cookies")]
    [InlineData("internet")]
    [InlineData("App Store")]
    [InlineData("Google Play")]
    [InlineData("iCloud Backup")]
    [InlineData("Auto Backup")]
    [InlineData("choose where")]
    [InlineData("delete the app")]
    [InlineData("new device")]
    [InlineData("reply")]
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
    public void 配信元のプライバシーポリシーへリンクする()
    {
        foreach (var html in new[] { Ja, En })
        {
            var hrefs = Hrefs(html);
            Assert.Contains(ApplePrivacyUrl, hrefs);
            Assert.Contains(GooglePrivacyUrl, hrefs);
        }
    }

    [Fact]
    public void リンクは配信元のhttpsと問い合わせのmailtoとページ内だけ()
    {
        foreach (var html in new[] { Ja, En })
        {
            foreach (var href in Hrefs(html))
            {
                var ok = href == ApplePrivacyUrl
                    || href == GooglePrivacyUrl
                    || href == "mailto:" + ExternalLinks.ContactEmail
                    || (href.StartsWith('#') && href.Length > 1);
                Assert.True(ok, href);
            }
        }
    }

    [Fact]
    public void 運営者と問い合わせ先と制定日がある()
    {
        foreach (var (html, established) in new[] { (Ja, "制定日"), (En, "Established") })
        {
            var body = BodyText(html);
            Assert.Contains("ken_mro", body, StringComparison.Ordinal);
            Assert.Contains("mailto:" + ExternalLinks.ContactEmail, html, StringComparison.Ordinal);
            Assert.Contains(ExternalLinks.ContactEmail, body, StringComparison.Ordinal);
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
        Assert.True(Headings(Ja).Count >= 9);
    }
}
