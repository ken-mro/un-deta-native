using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Accessibility;

/// <summary>
/// アクセシビリティ（SPEC「品質」）: すべてのボタンに読み上げの説明、見出しに HeadingLevel、
/// 文字サイズの拡大に追従（固定の高さ・折り返しなし・拡大の無効化をしない）、十分なコントラスト。
/// App（MAUI）は Core のテストから参照できないので、XAML・C# をファイルとして読んで確かめる。
/// </summary>
public partial class AccessibilityXamlTests
{
    private const string AppDir = "src/UnDeta.App";
    private const string StylesXaml = "src/UnDeta.App/Resources/Styles/Styles.xaml";

    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    private static IEnumerable<string> AppFiles(string pattern) =>
        Directory.EnumerateFiles(RepoFiles.PathOf(AppDir), pattern, SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    /// <summary>画面・部品の XAML（App.xaml・Styles・Colors は除く）。</summary>
    private static IEnumerable<string> ViewXamlFiles() =>
        AppFiles("*.xaml").Where(p => !p.Contains($"{Path.DirectorySeparatorChar}Resources{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                      && Path.GetFileName(p) is not ("App.xaml" or "AppShell.xaml"));

    private static XDocument Load(string path) => XDocument.Load(path);

    private static string Rel(string path) => Path.GetRelativePath(RepoFiles.Root, path);

    private static string? Attr(XElement e, string name) => (string?)e.Attribute(name);

    private static string? StyleKey(XElement e)
    {
        var style = Attr(e, "Style");
        if (style is null)
        {
            return null;
        }

        var m = StaticResource().Match(style);
        return m.Success ? m.Groups["key"].Value : null;
    }

    [GeneratedRegex(@"\{StaticResource\s+(?<key>[A-Za-z0-9_.]+)\s*\}")]
    private static partial Regex StaticResource();

    private static Dictionary<string, XElement> Styles() =>
        Load(RepoFiles.PathOf(StylesXaml)).Descendants(Maui + "Style")
            .Where(s => s.Attribute(X + "Key") is not null)
            .ToDictionary(s => (string)s.Attribute(X + "Key")!, StringComparer.Ordinal);

    private static string? StyleSetter(XElement style, string property) =>
        style.Elements(Maui + "Setter").Where(s => Attr(s, "Property") == property).Select(s => Attr(s, "Value")).FirstOrDefault();

    public static TheoryData<string> ViewXamls()
    {
        var data = new TheoryData<string>();
        foreach (var f in ViewXamlFiles())
        {
            data.Add(Rel(f));
        }

        return data;
    }

    [Fact]
    public void There_are_view_xaml_files_to_check()
    {
        var names = ViewXamlFiles().Select(Path.GetFileName).ToList();
        Assert.Contains("MainPage.xaml", names);
        Assert.Contains("BackupPage.xaml", names);
        Assert.Contains("AboutPage.xaml", names);
        Assert.Contains("LegalPage.xaml", names);
        Assert.Contains("CalendarView.xaml", names);
        Assert.Contains("HeatmapView.xaml", names);
        Assert.Contains("DayRecordSheetPage.xaml", names);
    }

    // ---- 読み上げの説明 ----

    [Theory]
    [MemberData(nameof(ViewXamls))]
    public void Every_button_has_a_semantic_description(string file)
    {
        var buttons = Load(RepoFiles.PathOf(file)).Descendants()
            .Where(e => e.Name == Maui + "Button" || e.Name == Maui + "ImageButton")
            .ToList();
        foreach (var b in buttons)
        {
            var description = Attr(b, "SemanticProperties.Description");
            Assert.False(string.IsNullOrWhiteSpace(description), $"{file}: {b.Name.LocalName} ({Attr(b, "Text") ?? (string?)b.Attribute(X + "Name") ?? "?"}) に SemanticProperties.Description がありません");
        }
    }

    [Theory]
    [MemberData(nameof(ViewXamls))]
    public void Text_buttons_describe_themselves_with_the_same_text(string file)
    {
        // 文字のあるボタンは、見える文字と読み上げをそろえる（音声操作で見える文字が通じるように）
        foreach (var b in Load(RepoFiles.PathOf(file)).Descendants(Maui + "Button"))
        {
            var text = Attr(b, "Text");
            if (text is null || !text.StartsWith("{Binding", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.Equal(text, Attr(b, "SemanticProperties.Description"));
        }
    }

    [Fact]
    public void Buttons_made_in_code_get_a_semantic_description()
    {
        foreach (var file in AppFiles("*.cs"))
        {
            var code = File.ReadAllText(file);
            var made = Regex.Matches(code, @"new\s+(?:Image)?Button\b").Count;
            if (made == 0)
            {
                continue;
            }

            var described = Regex.Matches(code, @"SemanticProperties\.SetDescription\(").Count;
            Assert.True(described >= made, $"{Rel(file)}: コードで作るボタン {made} 個に対して SetDescription が {described} 個");
        }
    }

    [Theory]
    [MemberData(nameof(ViewXamls))]
    public void Images_and_drawings_are_described_or_hidden(string file)
    {
        // 画像・描画は読み上げの説明を持つか、読み上げの対象外にする
        var visuals = Load(RepoFiles.PathOf(file)).Descendants()
            .Where(e => e.Name == Maui + "Image" || e.Name == Maui + "GraphicsView");
        foreach (var v in visuals)
        {
            var described = !string.IsNullOrWhiteSpace(Attr(v, "SemanticProperties.Description"));
            var hidden = Attr(v, "AutomationProperties.IsInAccessibleTree") == "False";
            Assert.True(described || hidden, $"{file}: {v.Name.LocalName} に説明がなく、読み上げの対象外でもありません");
        }
    }

    // ---- 見出し ----

    [Theory]
    [InlineData("Headline", "Level1")]
    [InlineData("SubHeadline", "Level2")]
    public void Heading_styles_set_the_heading_level(string style, string level) =>
        Assert.Equal(level, StyleSetter(Styles()[style], "SemanticProperties.HeadingLevel"));

    private static string? HeadingLevelOf(XElement label, Dictionary<string, XElement> styles)
    {
        var own = Attr(label, "SemanticProperties.HeadingLevel");
        if (own is not null)
        {
            return own;
        }

        var key = StyleKey(label);
        return key is not null && styles.TryGetValue(key, out var style)
            ? StyleSetter(style, "SemanticProperties.HeadingLevel")
            : null;
    }

    [Theory]
    [InlineData("src/UnDeta.App/MainPage.xaml")]
    [InlineData("src/UnDeta.App/BackupPage.xaml")]
    [InlineData("src/UnDeta.App/AboutPage.xaml")]
    [InlineData("src/UnDeta.App/LegalPage.xaml")]
    [InlineData("src/UnDeta.App/DayRecordSheetPage.xaml")]
    public void Each_page_has_exactly_one_level1_heading(string file)
    {
        var styles = Styles();
        var level1 = Load(RepoFiles.PathOf(file)).Descendants(Maui + "Label")
            .Count(l => HeadingLevelOf(l, styles) == "Level1");
        Assert.Equal(1, level1);
    }

    [Theory]
    [InlineData("src/UnDeta.App/Controls/CalendarView.xaml")]
    [InlineData("src/UnDeta.App/Controls/HeatmapView.xaml")]
    public void Home_sections_start_with_a_level2_heading(string file)
    {
        var styles = Styles();
        var first = Load(RepoFiles.PathOf(file)).Descendants(Maui + "Label").First();
        Assert.Equal("Level2", HeadingLevelOf(first, styles));
    }

    // ---- 文字サイズの拡大 ----

    [Fact]
    public void Font_auto_scaling_is_never_turned_off()
    {
        foreach (var file in AppFiles("*.xaml").Concat(AppFiles("*.cs")))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("FontAutoScalingEnabled=\"False\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("FontAutoScalingEnabled = false", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Text_styles_do_not_fix_the_height_or_width()
    {
        // 文字を持つ部品のスタイルは最小の大きさだけを決め、拡大した文字で切れないようにする
        foreach (var style in Load(RepoFiles.PathOf(StylesXaml)).Descendants(Maui + "Style"))
        {
            var target = Attr(style, "TargetType");
            if (target is not ("Label" or "Button" or "Entry" or "Editor"))
            {
                continue;
            }

            var key = (string?)style.Attribute(X + "Key") ?? "(implicit)";
            Assert.Null(StyleSetter(style, "HeightRequest"));
            Assert.True(StyleSetter(style, "WidthRequest") is null, $"{target} {key} に WidthRequest があります");
        }
    }

    [Theory]
    [MemberData(nameof(ViewXamls))]
    public void Text_elements_do_not_fix_the_height(string file)
    {
        var fixedHeight = Load(RepoFiles.PathOf(file)).Descendants()
            .Where(e => e.Name == Maui + "Label" || e.Name == Maui + "Button" || e.Name == Maui + "Entry" || e.Name == Maui + "Editor")
            .Where(e => Attr(e, "HeightRequest") is not null)
            .Select(e => e.Name.LocalName)
            .ToList();
        Assert.Empty(fixedHeight);
    }

    [Theory]
    [MemberData(nameof(ViewXamls))]
    public void Labels_wrap_instead_of_being_cut(string file)
    {
        var noWrap = Load(RepoFiles.PathOf(file)).Descendants(Maui + "Label")
            .Where(l => Attr(l, "LineBreakMode") is "NoWrap" or "HeadTruncation" or "TailTruncation" or "MiddleTruncation"
                        || Attr(l, "MaxLines") is not null)
            .Select(l => (string?)l.Attribute(X + "Name") ?? Attr(l, "Text") ?? "?")
            .ToList();
        Assert.Empty(noWrap);
    }

    // ---- コントラスト ----

    public static TheoryData<RecordStatus> Statuses => new() { RecordStatus.None, RecordStatus.Done, RecordStatus.Little };

    [Theory]
    [MemberData(nameof(Statuses))]
    public void Calendar_day_numbers_are_readable_in_both_themes(RecordStatus status)
    {
        var look = CalendarCellAppearance.For(status, isToday: false, isEnabled: true);
        var bg = look.Background ?? AppPalette.Surface;
        Assert.True(ColorContrast.Ratio(look.Text.Light, bg.Light) >= 4.5, $"{status} light");
        Assert.True(ColorContrast.Ratio(look.Text.Dark, bg.Dark) >= 4.5, $"{status} dark");
    }

    [Theory]
    [MemberData(nameof(Statuses))]
    public void Today_outline_stands_out_from_the_card_in_both_themes(RecordStatus status)
    {
        var outline = CalendarCellAppearance.For(status, isToday: true, isEnabled: true).Outline!;
        Assert.True(ColorContrast.Ratio(outline.Light, AppPalette.Surface.Light) >= 3.0);
        Assert.True(ColorContrast.Ratio(outline.Dark, AppPalette.Surface.Dark) >= 3.0);
        Assert.True(ColorContrast.Ratio(HeatmapCellAppearance.TodayOutline.Light, AppPalette.Surface.Light) >= 3.0);
        Assert.True(ColorContrast.Ratio(HeatmapCellAppearance.TodayOutline.Dark, AppPalette.Surface.Dark) >= 3.0);
    }

    [Fact]
    public void Little_cells_have_a_border_that_stands_out_from_the_card()
    {
        // 「ちょっと出た」は色だけでなく枠でも区別する（枠は面に対して 3:1 以上）
        var look = CalendarCellAppearance.For(RecordStatus.Little, isToday: false, isEnabled: true);
        Assert.NotNull(look.Border);
        Assert.True(look.BorderWidth >= 2);
        Assert.True(ColorContrast.Ratio(look.Border!.Light, AppPalette.Surface.Light) >= 3.0);
        Assert.True(ColorContrast.Ratio(look.Border.Dark, AppPalette.Surface.Dark) >= 3.0);
    }

    [Fact]
    public void Heatmap_labels_are_readable_on_the_card()
    {
        var c = HeatmapCellAppearance.LabelColor;
        Assert.True(ColorContrast.Ratio(c.Light, AppPalette.Surface.Light) >= 4.5);
        Assert.True(ColorContrast.Ratio(c.Dark, AppPalette.Surface.Dark) >= 4.5);
    }
}
