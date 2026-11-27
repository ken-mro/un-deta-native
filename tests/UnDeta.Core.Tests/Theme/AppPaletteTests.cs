using System.Text.RegularExpressions;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// 配色（SPEC「機能」6: ダークモードは OS 設定に追従、配色は PWA 版 reference/pwa/styles.css の色を使う）。
/// PWA 版の CSS 変数と1対1で一致し、文字と背景の組み合わせが読めるコントラストであることを固定する。
/// </summary>
public partial class AppPaletteTests
{
    [GeneratedRegex(@"--(?<name>[a-z-]+):\s*(?<value>#[0-9a-fA-F]{6})\s*;")]
    private static partial Regex CssColorVar();

    private static Dictionary<string, string> CssVars(string block) =>
        CssColorVar().Matches(block).ToDictionary(
            m => m.Groups["name"].Value,
            m => m.Groups["value"].Value.ToUpperInvariant());

    private static (Dictionary<string, string> Light, Dictionary<string, string> Dark) PwaColors()
    {
        var css = RepoFiles.ReadText("reference/pwa/styles.css");
        var darkStart = css.IndexOf("@media (prefers-color-scheme: dark)", StringComparison.Ordinal);
        Assert.True(darkStart > 0);
        var lightBlock = css[..darkStart];
        var darkEnd = css.IndexOf("}\n}", darkStart, StringComparison.Ordinal);
        Assert.True(darkEnd > darkStart);
        var darkBlock = css[darkStart..darkEnd];
        return (CssVars(lightBlock), CssVars(darkBlock));
    }

    private static string KebabToPascal(string kebab) =>
        string.Concat(kebab.Split('-').Select(p => char.ToUpperInvariant(p[0]) + p[1..]));

    [Fact]
    public void Palette_has_every_pwa_color_with_same_light_and_dark_values()
    {
        var (light, dark) = PwaColors();
        Assert.Equal(18, light.Count);
        Assert.Equal(light.Keys.Order(), dark.Keys.Order());

        var expected = light.Keys
            .Select(k => new ThemeColor(KebabToPascal(k), light[k], dark[k]))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .ToList();
        var actual = AppPalette.All.OrderBy(c => c.Name, StringComparer.Ordinal).ToList();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Palette_names_are_unique()
    {
        var names = AppPalette.All.Select(c => c.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Palette_values_are_uppercase_six_digit_hex()
    {
        foreach (var c in AppPalette.All)
        {
            Assert.Matches("^#[0-9A-F]{6}$", c.Light);
            Assert.Matches("^#[0-9A-F]{6}$", c.Dark);
        }
    }

    [Fact]
    public void Named_properties_point_to_the_same_entries()
    {
        Assert.Equal("#FBF8F3", AppPalette.Bg.Light);
        Assert.Equal("#1B1714", AppPalette.Bg.Dark);
        Assert.Equal("#9A5B1E", AppPalette.Accent.Light);
        Assert.Equal("#D99455", AppPalette.Accent.Dark);
        Assert.Contains(AppPalette.Text, AppPalette.All);
        Assert.Contains(AppPalette.WarnBorder, AppPalette.All);
    }

    [Fact]
    public void Light_and_dark_keys_append_theme_suffix()
    {
        Assert.Equal("BgLight", AppPalette.Bg.LightKey);
        Assert.Equal("BgDark", AppPalette.Bg.DarkKey);
    }

    // ---- コントラスト（WCAG 2.x の相対輝度）----

    [Theory]
    [InlineData("#000000", "#FFFFFF", 21.0)]
    [InlineData("#FFFFFF", "#FFFFFF", 1.0)]
    [InlineData("#777777", "#FFFFFF", 4.48)]
    public void Contrast_ratio_matches_wcag(string a, string b, double expected) =>
        Assert.Equal(expected, ColorContrast.Ratio(a, b), 2);

    [Fact]
    public void Contrast_ratio_is_symmetric() =>
        Assert.Equal(ColorContrast.Ratio("#9A5B1E", "#FFFFFF"), ColorContrast.Ratio("#FFFFFF", "#9A5B1E"), 10);

    [Theory]
    [InlineData("")]
    [InlineData("#FFF")]
    [InlineData("FFFFFF")]
    [InlineData("#GGGGGG")]
    [InlineData("#FFFFFFFF")]
    public void Contrast_rejects_invalid_hex(string bad) =>
        Assert.Throws<FormatException>(() => ColorContrast.Ratio(bad, "#FFFFFF"));

    public static TheoryData<string, string> TextPairs => new()
    {
        { nameof(AppPalette.Text), nameof(AppPalette.Bg) },
        { nameof(AppPalette.Text), nameof(AppPalette.Surface) },
        { nameof(AppPalette.TextMuted), nameof(AppPalette.Bg) },
        { nameof(AppPalette.TextMuted), nameof(AppPalette.Surface) },
        { nameof(AppPalette.AccentText), nameof(AppPalette.Accent) },
        { nameof(AppPalette.SecondaryText), nameof(AppPalette.Secondary) },
        { nameof(AppPalette.Danger), nameof(AppPalette.Bg) },
        { nameof(AppPalette.Danger), nameof(AppPalette.Surface) },
        { nameof(AppPalette.Bg), nameof(AppPalette.Danger) },
        { nameof(AppPalette.LittleText), nameof(AppPalette.LittleBg) },
        { nameof(AppPalette.WarnText), nameof(AppPalette.WarnBg) },
    };

    private static ThemeColor ByName(string name) => AppPalette.All.Single(c => c.Name == name);

    [Theory]
    [MemberData(nameof(TextPairs))]
    public void Text_pairs_meet_wcag_aa_in_both_themes(string foreground, string background)
    {
        var fg = ByName(foreground);
        var bg = ByName(background);
        Assert.True(ColorContrast.Ratio(fg.Light, bg.Light) >= 4.5, $"{foreground}/{background} light");
        Assert.True(ColorContrast.Ratio(fg.Dark, bg.Dark) >= 4.5, $"{foreground}/{background} dark");
    }

    [Theory]
    [InlineData(nameof(AppPalette.Focus), nameof(AppPalette.Bg))]
    [InlineData(nameof(AppPalette.Accent), nameof(AppPalette.Bg))]
    public void Non_text_indicators_meet_three_to_one_in_both_themes(string foreground, string background)
    {
        var fg = ByName(foreground);
        var bg = ByName(background);
        Assert.True(ColorContrast.Ratio(fg.Light, bg.Light) >= 3.0, $"{foreground}/{background} light");
        Assert.True(ColorContrast.Ratio(fg.Dark, bg.Dark) >= 3.0, $"{foreground}/{background} dark");
    }

    // ---- システムバー（ステータスバー・ナビゲーションバー）のアイコンの色 ----

    [Fact]
    public void System_bar_icons_are_dark_on_the_light_background() =>
        Assert.True(AppPalette.UseDarkSystemBarIcons(isDarkTheme: false));

    [Fact]
    public void System_bar_icons_are_light_on_the_dark_background() =>
        Assert.False(AppPalette.UseDarkSystemBarIcons(isDarkTheme: true));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Chosen_system_bar_icon_color_is_the_more_readable_one(bool isDarkTheme)
    {
        var bg = isDarkTheme ? AppPalette.Bg.Dark : AppPalette.Bg.Light;
        var black = ColorContrast.Ratio("#000000", bg);
        var white = ColorContrast.Ratio("#FFFFFF", bg);
        Assert.Equal(black > white, AppPalette.UseDarkSystemBarIcons(isDarkTheme));
    }
}
