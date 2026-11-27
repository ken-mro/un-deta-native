using System.Globalization;
using System.Xml.Linq;
using UnDeta.Core.Layout;
using UnDeta.Core.Resources.Strings;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 規約・ポリシー画面のヘッダー（戻るボタン＋題名＋右の空き）。日本語の「プライバシーポリシー」が字間のせいで
/// 2行になり「ー」だけ次の行に出ていた問題の再発防止。題名の大きさ・字間は <see cref="PageHeaderLayout"/>（Core）が決め、
/// 通常の文字サイズなら幅 360dp の端末でも日英の題名が1行に収まること、XAML がその値を使うことを確かめる。
/// </summary>
public sealed class PageHeaderLayoutTests
{
    private const string LegalPageXaml = "src/UnDeta.App/LegalPage.xaml";
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    public static TheoryData<string, string> LegalTitles()
    {
        var data = new TheoryData<string, string>();
        foreach (var lang in new[] { "ja", "en" })
        {
            foreach (var key in new[] { nameof(AppResources.About_TermsTitle), nameof(AppResources.About_PrivacyTitle) })
            {
                data.Add(lang, key);
            }
        }

        return data;
    }

    private static string Title(string lang, string key) =>
        AppResources.ResourceManager.GetString(key, CultureInfo.GetCultureInfo(lang))!;

    [Fact]
    public void Title_has_no_extra_character_spacing()
    {
        // 字間を広げると全角10文字の「プライバシーポリシー」が 1 文字ぶん以上はみ出す
        Assert.Equal(0, PageHeaderLayout.TitleCharacterSpacing);
    }

    [Fact]
    public void Title_is_smaller_than_the_home_headline_but_still_a_heading()
    {
        Assert.InRange(PageHeaderLayout.TitleFontSize, 18, 22);
    }

    [Fact]
    public void Available_width_subtracts_padding_and_both_side_columns()
    {
        // 360 - 20*2 - 48*2 - 8*2 = 208
        Assert.Equal(208, PageHeaderLayout.TitleAvailableWidth(360));
    }

    [Fact]
    public void Available_width_is_capped_by_the_medium_content_width()
    {
        Assert.Equal(AdaptiveLayout.MediumContentMaxWidth - 48 * 2 - 8 * 2, PageHeaderLayout.TitleAvailableWidth(1200));
    }

    [Theory]
    [InlineData("プライバシーポリシー", 10)]
    [InlineData("利用規約", 4)]
    public void Full_width_characters_are_one_em_each(string title, int chars)
    {
        Assert.Equal(chars * PageHeaderLayout.TitleFontSize, PageHeaderLayout.EstimateTitleWidth(title), 3);
    }

    [Fact]
    public void Half_width_text_is_narrower_than_full_width()
    {
        var latin = PageHeaderLayout.EstimateTitleWidth("Privacy Policy");
        Assert.True(latin > 0);
        Assert.True(latin < "Privacy Policy".Length * PageHeaderLayout.TitleFontSize);
    }

    [Fact]
    public void Old_style_would_not_fit_the_japanese_privacy_title()
    {
        // 以前の 24sp・字間 2（Android では約 0.125em）だと 411dp の端末でも収まらなかった
        var oldWidth = 10 * 24 * (1 + 2 * 0.0624);
        Assert.True(oldWidth > PageHeaderLayout.TitleAvailableWidth(411));
    }

    [Theory]
    [MemberData(nameof(LegalTitles))]
    public void Legal_titles_fit_on_one_line_on_the_narrowest_phone(string lang, string key)
    {
        var title = Title(lang, key);
        Assert.True(
            PageHeaderLayout.TitleFitsOnOneLine(title, PageHeaderLayout.NarrowestPhoneWidth),
            $"{lang}/{key}「{title}」の推定幅 {PageHeaderLayout.EstimateTitleWidth(title)} > {PageHeaderLayout.TitleAvailableWidth(PageHeaderLayout.NarrowestPhoneWidth)}");
    }

    [Fact]
    public void Too_long_title_does_not_fit()
    {
        Assert.False(PageHeaderLayout.TitleFitsOnOneLine(new string('あ', 20), PageHeaderLayout.NarrowestPhoneWidth));
    }

    private static XElement HeaderGrid()
    {
        var root = XDocument.Load(RepoFiles.PathOf(LegalPageXaml)).Root!;
        return root.Descendants(Maui + "Grid").Single(g => g.Attribute("ColumnDefinitions") is not null);
    }

    [Fact]
    public void Legal_page_header_columns_match_the_layout()
    {
        var grid = HeaderGrid();
        var side = PageHeaderLayout.SideColumnWidth.ToString(CultureInfo.InvariantCulture);
        Assert.Equal($"{side},*,{side}", grid.Attribute("ColumnDefinitions")!.Value);
        Assert.Equal(PageHeaderLayout.ColumnSpacing.ToString(CultureInfo.InvariantCulture), grid.Attribute("ColumnSpacing")!.Value);

        var outer = grid.Parent!;
        Assert.StartsWith(PageHeaderLayout.PagePadding.ToString(CultureInfo.InvariantCulture) + ",", outer.Attribute("Padding")!.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Legal_page_title_uses_the_layout_font_size_and_spacing()
    {
        var label = HeaderGrid().Elements(Maui + "Label").Single();
        Assert.Equal("{x:Static layout:PageHeaderLayout.TitleFontSize}", label.Attribute("FontSize")?.Value);
        Assert.Equal("{x:Static layout:PageHeaderLayout.TitleCharacterSpacing}", label.Attribute("CharacterSpacing")?.Value);
        // 収まらないとき（文字サイズを大きくしたとき）は省略せずに折り返す
        Assert.Null(label.Attribute("MaxLines"));
        Assert.Null(label.Attribute("LineBreakMode"));
    }
}
