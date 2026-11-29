using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 画面に AdaptiveLayout を当てていること（SPEC「折りたたみ端末・大画面・回転」）。
/// App（MAUI）は Core のテストから参照できないので、XAML・C# をファイルとして読んで確かめる。
/// </summary>
public partial class AdaptiveLayoutXamlTests
{
    private const string MainXaml = "src/UnDeta.App/MainPage.xaml";
    private const string MainCode = "src/UnDeta.App/MainPage.xaml.cs";

    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    private static XDocument LoadMain() => XDocument.Load(RepoFiles.PathOf(MainXaml));

    private static XElement Named(XDocument doc, string name) =>
        doc.Descendants().SingleOrDefault(e => (string?)e.Attribute(X + "Name") == name)
        ?? throw new Xunit.Sdk.XunitException($"MainPage.xaml に x:Name=\"{name}\" がありません");

    private static bool Contains(XElement area, string name) =>
        area.Descendants().Any(e => (string?)e.Attribute(X + "Name") == name);

    [Fact]
    public void Home_has_grid_with_three_areas()
    {
        var doc = LoadMain();
        var grid = Named(doc, "HomeGrid");

        Assert.Equal("Grid", grid.Name.LocalName);
        var areas = grid.Elements().Where(e => e.Attribute(X + "Name") is not null)
            .Select(e => (string)e.Attribute(X + "Name")!).ToList();
        Assert.Equal(["PrimaryArea", "SecondaryArea", "FooterArea"], areas);
    }

    [Fact]
    public void Primary_area_holds_today_buttons_and_days_since()
    {
        var doc = LoadMain();
        var primary = Named(doc, "PrimaryArea");

        Assert.True(Contains(primary, "RecordButtons"), "記録ボタンは左の区画に置く");
        Assert.True(Contains(primary, "BackupReminder"), "催促は左の区画に置く");
        Assert.Contains(primary.Descendants(), e => (string?)e.Attribute("Text") == "{Binding SinceText}");
        Assert.Contains(primary.Descendants(), e => (string?)e.Attribute("Text") == "{Binding TodayText}");
        Assert.Contains(primary.Descendants(), e => (string?)e.Attribute("Text") == "{Binding StatusText}");
    }

    [Fact]
    public void Secondary_area_holds_calendar_and_heatmap()
    {
        var doc = LoadMain();
        var secondary = Named(doc, "SecondaryArea");

        Assert.True(Contains(secondary, "MonthCalendar"));
        Assert.True(Contains(secondary, "HistoryHeatmap"));
    }

    [Fact]
    public void Footer_area_holds_navigation_buttons()
    {
        var doc = LoadMain();
        var footer = Named(doc, "FooterArea");

        Assert.True(Contains(footer, "OpenBackupButton"));
        Assert.True(Contains(footer, "OpenAboutButton"));
    }

    [Fact]
    public void Secondary_area_has_tabs_that_switch_calendar_and_history()
    {
        var doc = LoadMain();
        var secondary = Named(doc, "SecondaryArea");
        var tabBar = Named(doc, "TabBar");

        Assert.True(Contains(secondary, "TabBar"), "タブは右の区画の上に置く");
        Assert.Equal("{Binding ShowTabs}", (string?)tabBar.Attribute("IsVisible"));
        var calendarTab = Named(doc, "CalendarTab");
        var historyTab = Named(doc, "HistoryTab");
        Assert.Equal("{Binding SelectCalendarCommand}", (string?)calendarTab.Attribute("Command"));
        Assert.Equal("{Binding SelectHistoryCommand}", (string?)historyTab.Attribute("Command"));
        Assert.Equal("{Binding CalendarTabHint}", (string?)calendarTab.Attribute("SemanticProperties.Hint"));
        Assert.Equal("{Binding HistoryTabHint}", (string?)historyTab.Attribute("SemanticProperties.Hint"));
        // 選んでいるタブを強調する
        Assert.Contains(calendarTab.Descendants(), e => (string?)e.Attribute("Binding") == "{Binding IsCalendarSelected}");
        Assert.Contains(historyTab.Descendants(), e => (string?)e.Attribute("Binding") == "{Binding IsHistorySelected}");
        // 片方だけ出す（作り直さず見せ方だけ変えるので、表示中の月・まとめて記録・ヒートマップの位置は保たれる）
        Assert.Equal("{Binding ShowCalendar}", (string?)Named(doc, "MonthCalendar").Parent!.Attribute("IsVisible"));
        Assert.Equal("{Binding ShowHistory}", (string?)Named(doc, "HistoryHeatmap").Parent!.Attribute("IsVisible"));
    }

    [Fact]
    public void Main_page_tells_tabs_about_columns_and_closes_bubbles_on_switch()
    {
        var code = RepoFiles.ReadText(MainCode);

        Assert.Contains("HomeTabsViewModel", code, StringComparison.Ordinal);
        Assert.Contains(".IsTwoColumn = plan.ShowTabs", code, StringComparison.Ordinal);
        Assert.Contains("SelectionChanged", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Record_buttons_container_can_switch_direction()
    {
        var doc = LoadMain();
        var buttons = Named(doc, "RecordButtons");

        Assert.Equal("FlexLayout", buttons.Name.LocalName);
        Assert.Equal("Column", (string?)buttons.Attribute("Direction"));
    }

    [Fact]
    public void Main_page_reevaluates_layout_on_size_change_and_applies_plan()
    {
        var code = RepoFiles.ReadText(MainCode);

        Assert.Contains("SizeChanged", code, StringComparison.Ordinal);
        Assert.Contains("AdaptiveLayout.For(", code, StringComparison.Ordinal);
        Assert.Contains("HomeLayoutPlan.For(", code, StringComparison.Ordinal);
        foreach (var member in new[] { "Primary", "Secondary", "Footer", "ColumnGap", "MaxWidth", "RecordButtonsHorizontal", "DoneCharacterWidth", "RowCount", "LastRowFills", "ShowTabs" })
        {
            Assert.Contains($"plan.{member}", code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Home_root_has_no_fixed_max_width_literal()
    {
        var doc = LoadMain();
        var grid = Named(doc, "HomeGrid");

        Assert.Null(grid.Attribute("MaximumWidthRequest"));
        Assert.Equal("20,24,20,32", (string?)grid.Attribute("Padding"));
    }

    [Fact]
    public void Pages_take_max_width_from_core_constants()
    {
        var pages = new[] { "BackupPage.xaml", "AboutPage.xaml", "LegalPage.xaml", "MainPage.xaml", "DayRecordSheetPage.xaml" };
        foreach (var page in pages)
        {
            var text = RepoFiles.ReadText($"src/UnDeta.App/{page}");
            foreach (Match m in MaxWidth().Matches(text))
            {
                Assert.Matches(StaticLayout(), m.Groups["value"].Value);
            }
        }

        Assert.Contains("HomeLayoutPlan.PageMaxWidth", RepoFiles.ReadText("src/UnDeta.App/BackupPage.xaml"), StringComparison.Ordinal);
        Assert.Contains("HomeLayoutPlan.PageMaxWidth", RepoFiles.ReadText("src/UnDeta.App/AboutPage.xaml"), StringComparison.Ordinal);
        Assert.Contains("AdaptiveLayout.MediumContentMaxWidth", RepoFiles.ReadText("src/UnDeta.App/LegalPage.xaml"), StringComparison.Ordinal);
        Assert.Contains("HomeLayoutPlan.PageMaxWidth", RepoFiles.ReadText("src/UnDeta.App/DayRecordSheetPage.xaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Home_scrolls_to_top_when_column_count_changes()
    {
        // 開閉で1列↔2列が切り替わったら、ページの ScrollView を先頭に戻す（判断は HomeLayoutPlan.ShouldScrollToTop）
        var scroll = LoadMain().Descendants().First(e => e.Name.LocalName == "ScrollView");
        Assert.Equal("HomeScroll", (string?)scroll.Attribute(X + "Name"));
        var code = RepoFiles.ReadText(MainCode);
        Assert.Contains("HomeLayoutPlan.ShouldScrollToTop(", code, StringComparison.Ordinal);
        Assert.Contains("HomeScroll.ScrollToAsync(0, 0, false)", code, StringComparison.Ordinal);
    }

    [GeneratedRegex("MaximumWidthRequest=\"(?<value>[^\"]*)\"")]
    private static partial Regex MaxWidth();

    [GeneratedRegex(@"^\{x:Static\s+layout:(HomeLayoutPlan|AdaptiveLayout)\.[A-Za-z]+\}$")]
    private static partial Regex StaticLayout();
}
