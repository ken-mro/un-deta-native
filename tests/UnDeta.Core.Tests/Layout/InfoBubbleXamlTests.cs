using System.Xml.Linq;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 説明文は常には出さず、見出しの右の「ⓘ」の吹き出しで出す（SPEC「機能」4・5）。
/// App（MAUI）は Core のテストから参照できないので、XAML・C# をファイルとして読んで確かめる。
/// </summary>
public sealed class InfoBubbleXamlTests
{
    private const string CalendarXaml = "src/UnDeta.App/Controls/CalendarView.xaml";
    private const string HeatmapXaml = "src/UnDeta.App/Controls/HeatmapView.xaml";
    private const string ButtonXaml = "src/UnDeta.App/Controls/InfoButton.xaml";
    private const string BubbleXaml = "src/UnDeta.App/Controls/InfoBubble.xaml";
    private const string BubbleCode = "src/UnDeta.App/Controls/InfoBubble.xaml.cs";
    private const string OverlayCode = "src/UnDeta.App/Controls/OverlayLayout.cs";
    private const string MainCode = "src/UnDeta.App/MainPage.xaml.cs";

    private static IEnumerable<XElement> Elements(string path, string localName) =>
        XDocument.Load(RepoFiles.PathOf(path)).Descendants().Where(e => e.Name.LocalName == localName);

    [Fact]
    public void Description_texts_are_not_always_shown_as_labels()
    {
        Assert.DoesNotContain(Elements(CalendarXaml, "Label"), l => (string?)l.Attribute("Text") == "{Binding Texts.BulkInstruction}");
        Assert.DoesNotContain(Elements(HeatmapXaml, "Label"), l => (string?)l.Attribute("Text") == "{Binding Texts.Hint}");
    }

    [Theory]
    [InlineData(CalendarXaml, "BulkInfo")]
    [InlineData(HeatmapXaml, "Info")]
    public void Section_has_info_button_and_bubble_bound_to_core(string path, string property)
    {
        var button = Assert.Single(Elements(path, "InfoButton"));
        var bubble = Assert.Single(Elements(path, "InfoBubble"));

        Assert.Equal($"{{Binding {property}}}", (string?)button.Attribute("BindingContext"));
        Assert.Equal($"{{Binding {property}}}", (string?)bubble.Attribute("BindingContext"));
        // 吹き出しは下の内容をずらさないよう、重ねる入れ物（OverlayLayout）の上に置く
        Assert.Equal("OverlayLayout", bubble.Parent!.Name.LocalName);
    }

    [Fact]
    public void Info_button_is_shown_only_while_available()
    {
        var root = XDocument.Load(RepoFiles.PathOf(ButtonXaml)).Root!;

        // カレンダーの ⓘ はまとめて記録の間だけ（BulkInfo.IsAvailable、Core でテスト）
        Assert.Equal("{Binding IsAvailable}", (string?)root.Attribute("IsVisible"));
    }

    [Fact]
    public void Info_button_is_a_large_enough_target_with_a_localized_description()
    {
        var xaml = RepoFiles.ReadText(ButtonXaml);
        var root = XDocument.Load(RepoFiles.PathOf(ButtonXaml)).Root!;

        Assert.Equal("48", (string?)root.Attribute("WidthRequest"));
        Assert.Equal("48", (string?)root.Attribute("HeightRequest"));
        Assert.Contains("SemanticProperties.Description=\"{Binding ButtonDescription}\"", xaml);
        Assert.Contains("Command=\"{Binding ToggleCommand}\"", xaml);
    }

    [Fact]
    public void Bubble_is_theme_aware_and_announces_when_opened()
    {
        var xaml = RepoFiles.ReadText(BubbleXaml);
        var code = RepoFiles.ReadText(BubbleCode);

        Assert.Contains("AppThemeBinding", xaml);
        Assert.Contains("{Binding Text}", xaml);
        Assert.Contains("{Binding IsOpen}", xaml);
        Assert.Contains("InfoBubblePlacement.For(", code);
        Assert.Contains("SemanticScreenReader.Announce(", code);
    }

    [Fact]
    public void Overlay_layout_sizes_itself_by_the_content_only()
    {
        var code = RepoFiles.ReadText(OverlayCode);

        Assert.Contains("ILayoutManager", code);
    }

    [Fact]
    public void Home_closes_bubbles_on_outside_tap_and_keeps_one_open()
    {
        var code = RepoFiles.ReadText(MainCode);

        Assert.Contains("new InfoBubbleGroup(", code);
        Assert.Contains("CloseAll()", code);
        Assert.Contains("TapGestureRecognizer", code);
    }

    /// <summary>
    /// 2列ではタブ「カレンダー｜これまでの記録」と同じ言葉になるので、カードの見出しの文字を出さない（オーナーの依頼 2026-11-29）。
    /// ⓘ は見出しの行に残し、見出しがないときはカードの右上に寄せる。
    /// </summary>
    [Theory]
    [InlineData(CalendarXaml, "src/UnDeta.App/Controls/CalendarView.xaml.cs")]
    [InlineData(HeatmapXaml, "src/UnDeta.App/Controls/HeatmapView.xaml.cs")]
    public void Section_heading_can_be_hidden_and_info_moves_to_the_right(string xamlPath, string codePath)
    {
        var heading = Assert.Single(Elements(xamlPath, "Label"), l => (string?)l.Attribute("Text") == "{Binding Texts.SectionTitle}");
        Assert.Equal("SectionHeading", (string?)heading.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")));
        Assert.Equal("HeadingRow", (string?)heading.Parent!.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")));

        var code = RepoFiles.ReadText(codePath);
        Assert.Contains("public bool ShowHeading", code);
        Assert.Contains("SectionHeading.IsVisible", code);
        Assert.Contains("LayoutOptions.End", code);
    }

    [Fact]
    public void Home_applies_section_heading_visibility_from_the_plan()
    {
        var code = RepoFiles.ReadText(MainCode);

        Assert.Contains("MonthCalendar.ShowHeading = plan.ShowSectionHeadings", code);
        Assert.Contains("HistoryHeatmap.ShowHeading = plan.ShowSectionHeadings", code);
    }
}
