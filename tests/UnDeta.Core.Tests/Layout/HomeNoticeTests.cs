using System.Xml.Linq;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 「データはこの端末の中だけに保存されます」はホームには出さず、「このアプリについて」だけに書く
/// （SPEC「データは端末内のみ」、2026-11-29 の改訂）。
/// </summary>
public sealed class HomeNoticeTests
{
    [Fact]
    public void Home_page_does_not_show_local_only_notice()
    {
        var xaml = RepoFiles.ReadText("src/UnDeta.App/MainPage.xaml");

        Assert.DoesNotContain("LocalOnly", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_texts_have_no_local_only_notice()
    {
        Assert.Null(typeof(HomeTexts).GetProperty("LocalOnly"));
        Assert.Null(typeof(AppResources).GetProperty("Home_LocalOnly"));
    }

    [Theory]
    [InlineData("src/UnDeta.Core/Resources/Strings/AppResources.resx")]
    [InlineData("src/UnDeta.Core/Resources/Strings/AppResources.ja.resx")]
    public void Resx_has_no_home_local_only_key(string path)
    {
        var names = XDocument.Load(RepoFiles.PathOf(path)).Root!.Elements("data")
            .Select(e => (string?)e.Attribute("name")).ToList();

        Assert.DoesNotContain("Home_LocalOnly", names);
        Assert.Contains("About_LocalOnly", names);
    }

    [Fact]
    public void About_page_still_shows_local_only_notice()
    {
        var xaml = RepoFiles.ReadText("src/UnDeta.App/AboutPage.xaml");

        Assert.Contains("{Binding Texts.LocalOnly}", xaml, StringComparison.Ordinal);
        Assert.Equal("データはこの端末の中だけに保存されます。", LocalizedTexts.About(new System.Globalization.CultureInfo("ja-JP")).LocalOnly);
    }
}
