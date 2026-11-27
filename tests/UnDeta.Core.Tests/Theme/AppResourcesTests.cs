using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// App 側の配色・スタイル・アイコン・スプラッシュが Core の配色（＝PWA 版の色）とそろっていることを固定する。
/// App（MAUI）は Core のテストから参照できないので、XAML・SVG・csproj をファイルとして読んで確かめる。
/// </summary>
public partial class AppResourcesTests
{
    private const string ColorsXaml = "src/UnDeta.App/Resources/Styles/Colors.xaml";
    private const string StylesXaml = "src/UnDeta.App/Resources/Styles/Styles.xaml";
    private const string AppCsproj = "src/UnDeta.App/UnDeta.App.csproj";
    private const string AppIcon = "src/UnDeta.App/Resources/AppIcon/appicon.svg";
    private const string AppIconFg = "src/UnDeta.App/Resources/AppIcon/appiconfg.svg";
    private const string Splash = "src/UnDeta.App/Resources/Splash/splash.svg";
    private const string AndroidColors = "src/UnDeta.App/Platforms/Android/Resources/values/colors.xml";

    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XmlComment();

    private static string WithoutComments(string xml) => XmlComment().Replace(xml, string.Empty);

    [GeneratedRegex(@"\{(?:StaticResource|DynamicResource)\s+(?<key>[A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex ResourceRef();

    private static Dictionary<string, string> ColorResources() =>
        XDocument.Parse(RepoFiles.ReadText(ColorsXaml))
            .Descendants(Maui + "Color")
            .ToDictionary(e => (string)e.Attribute(X + "Key")!, e => e.Value.Trim().ToUpperInvariant());

    private static HashSet<string> AllKeys(params string[] files) =>
        files.SelectMany(f => XDocument.Parse(RepoFiles.ReadText(f)).Descendants())
            .Select(e => (string?)e.Attribute(X + "Key"))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    // ---- Colors.xaml ----

    [Fact]
    public void Colors_xaml_defines_every_palette_color_for_light_and_dark()
    {
        var colors = ColorResources();
        foreach (var c in AppPalette.All)
        {
            Assert.True(colors.TryGetValue(c.LightKey, out var light), c.LightKey);
            Assert.Equal(c.Light, light);
            Assert.True(colors.TryGetValue(c.DarkKey, out var dark), c.DarkKey);
            Assert.Equal(c.Dark, dark);
        }
    }

    [Fact]
    public void Colors_xaml_has_no_template_colors()
    {
        var text = RepoFiles.ReadText(ColorsXaml);
        Assert.DoesNotContain("512BD4", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Magenta", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MidnightBlue", text, StringComparison.Ordinal);
    }

    // ---- Styles.xaml ----

    [Fact]
    public void Every_resource_reference_in_app_xaml_is_defined()
    {
        var keys = AllKeys(ColorsXaml, StylesXaml);
        var appDir = RepoFiles.PathOf("src/UnDeta.App");
        var xamlFiles = Directory.EnumerateFiles(appDir, "*.xaml", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(xamlFiles);

        foreach (var file in xamlFiles)
        {
            foreach (Match m in ResourceRef().Matches(WithoutComments(File.ReadAllText(file))))
            {
                Assert.True(keys.Contains(m.Groups["key"].Value), $"{Path.GetFileName(file)}: {m.Groups["key"].Value}");
            }
        }
    }

    [Fact]
    public void Styles_use_only_palette_colors()
    {
        var styles = WithoutComments(RepoFiles.ReadText(StylesXaml));
        var paletteKeys = AppPalette.All.SelectMany(c => new[] { c.LightKey, c.DarkKey }).ToHashSet(StringComparer.Ordinal);
        foreach (Match m in ResourceRef().Matches(styles))
        {
            var key = m.Groups["key"].Value;
            if (key.EndsWith("Light", StringComparison.Ordinal) || key.EndsWith("Dark", StringComparison.Ordinal))
            {
                Assert.Contains(key, paletteKeys);
            }
        }

        Assert.DoesNotMatch(@"Value=""#[0-9A-Fa-f]{3,8}""", styles);
        Assert.DoesNotContain("Gray", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("Primary", styles, StringComparison.Ordinal);
    }

    [Fact]
    public void Page_background_and_label_text_follow_the_os_theme()
    {
        var styles = RepoFiles.ReadText(StylesXaml);
        Assert.Contains("{AppThemeBinding Light={StaticResource BgLight}, Dark={StaticResource BgDark}}", styles, StringComparison.Ordinal);
        Assert.Contains("{AppThemeBinding Light={StaticResource TextLight}, Dark={StaticResource TextDark}}", styles, StringComparison.Ordinal);
        Assert.Contains("{AppThemeBinding Light={StaticResource AccentLight}, Dark={StaticResource AccentDark}}", styles, StringComparison.Ordinal);
    }

    [Fact]
    public void Interactive_controls_keep_minimum_touch_size()
    {
        var doc = XDocument.Parse(RepoFiles.ReadText(StylesXaml));
        foreach (var target in new[] { "Button", "ImageButton", "Editor", "Entry" })
        {
            var style = doc.Root!.Elements(Maui + "Style")
                .Single(s => (string?)s.Attribute("TargetType") == target && s.Attribute(X + "Key") is null);
            var setters = style.Elements(Maui + "Setter")
                .ToDictionary(s => (string)s.Attribute("Property")!, s => (string?)s.Attribute("Value"));
            Assert.True(double.Parse(setters["MinimumHeightRequest"]!, System.Globalization.CultureInfo.InvariantCulture) >= 48, target);
        }
    }

    // ---- アイコン・スプラッシュ（PWA 版のアイコンのキャラクター）----

    // PWA 版 icons/icon.svg のうんちキャラクターの形（目・口・頭の先）
    private static readonly string[] CharacterParts =
    [
        "M212 180Q220 120 262 92Q252 118 270 132Q300 150 300 180Z",
        "<circle cx=\"218\" cy=\"334\" r=\"13\"",
        "<circle cx=\"294\" cy=\"334\" r=\"13\"",
        "M232 362q24 20 48 0",
    ];

    [Theory]
    [InlineData(AppIconFg)]
    [InlineData(Splash)]
    public void Foreground_and_splash_draw_the_pwa_character(string file)
    {
        var svg = RepoFiles.ReadText(file);
        foreach (var part in CharacterParts)
        {
            Assert.Contains(part, svg, StringComparison.Ordinal);
        }

        Assert.Contains("#FBF8F3", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#2B2420", svg, StringComparison.OrdinalIgnoreCase);
        // 背景は MauiIcon / MauiSplashScreen の色で塗るので、前景には背景の四角を描かない
        Assert.DoesNotContain("#9A5B1E", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Icon_background_is_the_accent_color_without_rounded_corners()
    {
        var svg = RepoFiles.ReadText(AppIcon);
        Assert.Contains("#9A5B1E", svg, StringComparison.OrdinalIgnoreCase);
        // 角丸は OS がマスクするので、背景は四角のまま
        Assert.DoesNotContain("rx=", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AppIcon)]
    [InlineData(AppIconFg)]
    [InlineData(Splash)]
    public void Svgs_have_no_template_artwork_or_external_references(string file)
    {
        var svg = RepoFiles.ReadText(file);
        Assert.DoesNotContain("512BD4", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<image", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<text", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<!DOCTYPE", svg, StringComparison.OrdinalIgnoreCase);
        _ = XDocument.Parse(svg);
    }

    [Fact]
    public void Csproj_icon_and_splash_use_the_accent_color()
    {
        var doc = XDocument.Parse(RepoFiles.ReadText(AppCsproj));
        var icon = doc.Descendants("MauiIcon").Single();
        Assert.Equal("Resources\\AppIcon\\appicon.svg", (string?)icon.Attribute("Include"));
        Assert.Equal("Resources\\AppIcon\\appiconfg.svg", (string?)icon.Attribute("ForegroundFile"));
        Assert.Equal(AppPalette.Accent.Light, ((string?)icon.Attribute("Color"))?.ToUpperInvariant());

        var splash = doc.Descendants("MauiSplashScreen").Single();
        Assert.Equal("Resources\\Splash\\splash.svg", (string?)splash.Attribute("Include"));
        Assert.Equal(AppPalette.Accent.Light, ((string?)splash.Attribute("Color"))?.ToUpperInvariant());
    }

    [Fact]
    public void Android_theme_colors_use_the_accent_color()
    {
        var colors = XDocument.Parse(RepoFiles.ReadText(AndroidColors)).Descendants("color")
            .ToDictionary(e => (string)e.Attribute("name")!, e => e.Value.Trim().ToUpperInvariant());
        Assert.Equal(AppPalette.Accent.Light, colors["colorPrimary"]);
        Assert.Equal(AppPalette.Accent.Light, colors["colorPrimaryDark"]);
        Assert.Equal(AppPalette.Accent.Light, colors["colorAccent"]);
    }
}
