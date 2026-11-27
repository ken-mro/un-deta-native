using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Services;

public class ExternalLinksTests
{
    [Fact]
    public void Contact_email_is_the_spec_address_and_valid()
    {
        Assert.Equal("bacon.dev.6396@gmail.com", ExternalLinks.ContactEmail);
        Assert.True(ExternalLinks.IsValidEmailAddress(ExternalLinks.ContactEmail));
    }

    [Theory]
    [InlineData("https://www.apple.com/legal/privacy/")]
    [InlineData("https://policies.google.com/privacy")]
    [InlineData("https://ken-mro.github.io/un-deta/")]
    [InlineData("HTTPS://EXAMPLE.COM/a?b=c#d")]
    public void Https_urls_are_allowed(string url)
    {
        Assert.True(ExternalLinks.IsAllowedWebUri(url));
        Assert.True(ExternalLinks.IsAllowedWebUri(new Uri(url)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://example.com/")]            // 平文の http は開かない
    [InlineData("file:///etc/passwd")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("mailto:someone@example.com")]     // メールは ComposeEmailAsync で
    [InlineData("tel:0000")]
    [InlineData("intent://scan/#Intent;scheme=zxing;end")]
    [InlineData("ftp://example.com/")]
    [InlineData("https://user:pass@example.com/")] // 資格情報入りの URL
    [InlineData("https://user@example.com/")]
    [InlineData("/relative/path")]
    [InlineData("legal/terms.ja.html")]
    [InlineData("https://")]
    [InlineData("https:///nohost")]
    public void Other_urls_are_not_allowed(string? url)
    {
        Assert.False(ExternalLinks.IsAllowedWebUri(url));
    }

    [Fact]
    public void Null_and_relative_uri_objects_are_not_allowed()
    {
        Assert.False(ExternalLinks.IsAllowedWebUri((Uri?)null));
        Assert.False(ExternalLinks.IsAllowedWebUri(new Uri("legal/privacy.en.html", UriKind.Relative)));
    }

    [Theory]
    [InlineData("a@example.com")]
    [InlineData("first.last+tag@sub.example.co.jp")]
    [InlineData("under_score-1@x-y.example")]
    public void Valid_email_addresses(string address)
    {
        Assert.True(ExternalLinks.IsValidEmailAddress(address));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("plain")]
    [InlineData("@example.com")]
    [InlineData("a@")]
    [InlineData("a@localhost")]
    [InlineData("a@@example.com")]
    [InlineData("a@b@example.com")]
    [InlineData("a b@example.com")]
    [InlineData("a@example.com\r\nBcc: x@example.com")] // ヘッダーの差し込み
    [InlineData("a@example.com?subject=x")]
    [InlineData("a@example.com&cc=x@example.com")]
    [InlineData("<a@example.com>")]
    [InlineData("a@exa_mple.com")]
    [InlineData("a@example..com")]
    [InlineData("a@.example.com")]
    [InlineData("a@example.com.")]
    [InlineData("ａ@example.com")] // 全角
    public void Invalid_email_addresses(string? address)
    {
        Assert.False(ExternalLinks.IsValidEmailAddress(address));
    }

    [Fact]
    public void Too_long_email_address_is_invalid()
    {
        var address = new string('a', 64) + "@" + string.Join(".", Enumerable.Repeat(new string('b', 60), 4)) + ".com";
        Assert.True(address.Length > 254);
        Assert.False(ExternalLinks.IsValidEmailAddress(address));
    }
}
