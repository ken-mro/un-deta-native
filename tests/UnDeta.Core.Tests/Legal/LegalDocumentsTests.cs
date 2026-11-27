using UnDeta.Core.Formatting;
using UnDeta.Core.Legal;

namespace UnDeta.Core.Tests.Legal;

/// <summary>
/// 規約・ポリシーの同梱 HTML の場所（SPEC「利用規約・プライバシーポリシー」: Resources/Raw/legal/ に ja / en）と、
/// 画面の遷移で渡す値。
/// </summary>
public sealed class LegalDocumentsTests
{
    [Theory]
    [InlineData(LegalDocument.Terms, DisplayLanguage.Japanese, "legal/terms.ja.html")]
    [InlineData(LegalDocument.Terms, DisplayLanguage.English, "legal/terms.en.html")]
    [InlineData(LegalDocument.Privacy, DisplayLanguage.Japanese, "legal/privacy.ja.html")]
    [InlineData(LegalDocument.Privacy, DisplayLanguage.English, "legal/privacy.en.html")]
    public void AssetPath_言語に合わせた同梱HTML(LegalDocument doc, DisplayLanguage lang, string expected)
    {
        Assert.Equal(expected, LegalDocuments.AssetPath(doc, lang));
    }

    [Fact]
    public void AssetPath_未知の値は例外()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LegalDocuments.AssetPath((LegalDocument)99, DisplayLanguage.English));
        Assert.Throws<ArgumentOutOfRangeException>(() => LegalDocuments.AssetPath(LegalDocument.Terms, (DisplayLanguage)99));
    }

    [Theory]
    [InlineData(LegalDocument.Terms)]
    [InlineData(LegalDocument.Privacy)]
    public void RouteValue_往復できる(LegalDocument doc)
    {
        var value = LegalDocuments.RouteValue(doc);
        Assert.True(LegalDocuments.TryParseRouteValue(value, out var parsed));
        Assert.Equal(doc, parsed);
    }

    [Fact]
    public void RouteValue_決まった文字()
    {
        Assert.Equal("terms", LegalDocuments.RouteValue(LegalDocument.Terms));
        Assert.Equal("privacy", LegalDocuments.RouteValue(LegalDocument.Privacy));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Terms")]
    [InlineData("1")]
    [InlineData("../terms")]
    [InlineData("terms.ja.html")]
    [InlineData("license")]
    public void TryParseRouteValue_決まった文字以外は受け付けない(string? value)
    {
        Assert.False(LegalDocuments.TryParseRouteValue(value, out _));
    }

    [Fact]
    public void 同梱HTMLがアプリのRawに4つともある()
    {
        foreach (var doc in new[] { LegalDocument.Terms, LegalDocument.Privacy })
        {
            foreach (var lang in new[] { DisplayLanguage.Japanese, DisplayLanguage.English })
            {
                var path = RepoFiles.PathOf("src/UnDeta.App/Resources/Raw/" + LegalDocuments.AssetPath(doc, lang));
                Assert.True(File.Exists(path), path);
            }
        }
    }

    [Fact]
    public void 同梱HTMLは外部の資源を読まずスクリプトを持たない()
    {
        foreach (var file in Directory.GetFiles(RepoFiles.PathOf("src/UnDeta.App/Resources/Raw/legal"), "*.html"))
        {
            var html = File.ReadAllText(file);
            Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<iframe", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<link", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("src=", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@import", html, StringComparison.OrdinalIgnoreCase);
            // WebView 側でも外部の読み込み・スクリプトを止める（CSP）
            Assert.Contains("Content-Security-Policy", html, StringComparison.Ordinal);
            Assert.Contains("default-src 'none'", html, StringComparison.Ordinal);
            Assert.True(html.Length <= LegalPageViewModelLimits.MaxBytes, file);
        }
    }

    private static class LegalPageViewModelLimits
    {
        public const int MaxBytes = UnDeta.Core.ViewModels.LegalPageViewModel.MaxDocumentBytes;
    }
}
