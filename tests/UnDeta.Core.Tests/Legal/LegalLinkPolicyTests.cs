using UnDeta.Core.Legal;
using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Legal;

/// <summary>
/// 規約・ポリシーを表示する WebView の遷移の判定（CLAUDE.md: 同梱 HTML だけを表示し、外部 URL への遷移は止めて
/// ユーザーがタップしたときだけ OS のブラウザで開く）。
/// </summary>
public sealed class LegalLinkPolicyTests
{
    [Theory]
    [InlineData("about:blank")]
    [InlineData("file:///android_asset/")]
    [InlineData("file:///var/containers/Bundle/Application/X/UnDeta.App.app/")]
    public void 読み込み前_同梱HTMLの読み込みは許す(string url)
    {
        Assert.Equal(LegalLinkAction.Allow, LegalLinkPolicy.Decide(url, documentLoaded: false).Action);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("mailto:" + ExternalLinks.ContactEmail)]
    [InlineData("http://example.com/")]
    [InlineData("data:text/html,hi")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file://server/share/a.html")]
    [InlineData("content://com.example/a")]
    public void 読み込み前_それ以外はすべて止める(string url)
    {
        Assert.Equal(LegalLinkAction.Block, LegalLinkPolicy.Decide(url, documentLoaded: false).Action);
    }

    [Fact]
    public void 読み込み後_httpsのリンクはOSのブラウザで開く()
    {
        var d = LegalLinkPolicy.Decide("https://www.apple.example/legal/privacy/", documentLoaded: true);
        Assert.Equal(LegalLinkAction.OpenBrowser, d.Action);
        Assert.Equal(new Uri("https://www.apple.example/legal/privacy/"), d.WebUri);
        Assert.Null(d.EmailAddress);
    }

    [Theory]
    [InlineData("mailto:" + ExternalLinks.ContactEmail)]
    [InlineData("mailto:" + ExternalLinks.ContactEmail + "?subject=hello&body=x")]
    [InlineData("MAILTO:" + ExternalLinks.ContactEmail)]
    [InlineData("mailto:bacon.dev.6396%40gmail.com")]
    public void 読み込み後_mailtoは宛先だけを取り出してメールアプリへ(string url)
    {
        var d = LegalLinkPolicy.Decide(url, documentLoaded: true);
        Assert.Equal(LegalLinkAction.ComposeEmail, d.Action);
        Assert.Equal(ExternalLinks.ContactEmail, d.EmailAddress);
        Assert.Null(d.WebUri);
    }

    [Theory]
    [InlineData("mailto:")]
    [InlineData("mailto:a@b.com,c@d.com")]
    [InlineData("mailto:a@b.com%0D%0ABcc:x@y.com")]
    [InlineData("mailto:not-an-address")]
    public void 読み込み後_不正なmailtoは止める(string url)
    {
        Assert.Equal(LegalLinkAction.Block, LegalLinkPolicy.Decide(url, documentLoaded: true).Action);
    }

    [Theory]
    [InlineData("about:blank#contact")]
    [InlineData("file:///android_asset/#section-1")]
    public void 読み込み後_ページ内のリンクは許す(string url)
    {
        Assert.Equal(LegalLinkAction.Allow, LegalLinkPolicy.Decide(url, documentLoaded: true).Action);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("about:blank")]
    [InlineData("about:blank#")]
    [InlineData("file:///android_asset/other.html")]
    [InlineData("file://server/share/#a")]
    [InlineData("http://example.com/")]
    [InlineData("https://user:pass@example.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("intent://scan/#Intent;scheme=x;end")]
    [InlineData("tel:0123456789")]
    [InlineData("legal/terms.ja.html")]
    [InlineData("not a url")]
    public void 読み込み後_それ以外はすべて止める(string? url)
    {
        var d = LegalLinkPolicy.Decide(url, documentLoaded: true);
        Assert.Equal(LegalLinkAction.Block, d.Action);
        Assert.Null(d.WebUri);
        Assert.Null(d.EmailAddress);
    }
}
