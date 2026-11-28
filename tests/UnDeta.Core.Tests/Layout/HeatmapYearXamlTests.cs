using System.Xml.Linq;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// ヒートマップの年の切り替え（SPEC「機能」5 の改訂）: 見出しの下にカレンダーと同じ形の ‹ › と「YYYY年」・その年の
/// 「出た N日（ちょっと M日）」を置き、‹ › は Core のコマンドにつなぐ。年を切り替えたら横スクロールを最初の位置に戻し、
/// 今年は今日の列が見えるようにする。未来の日は薄く描く。判断の中身は HeatmapViewModelTests・HeatmapLabelsTests・
/// HeatmapScrollAnchorTests で検査し、ここでは App（MAUI、Core のテストから参照できない）の XAML・C# をファイルとして読んで確かめる。
/// </summary>
public sealed class HeatmapYearXamlTests
{
    private const string HeatmapXaml = "src/UnDeta.App/Controls/HeatmapView.xaml";
    private const string HeatmapCode = "src/UnDeta.App/Controls/HeatmapView.xaml.cs";

    private static List<XElement> Elements(string localName) =>
        XDocument.Load(RepoFiles.PathOf(HeatmapXaml)).Descendants().Where(e => e.Name.LocalName == localName).ToList();

    [Theory]
    [InlineData("Heatmap.PreviousYearCommand", "Texts.PreviousYear", "&#x2039;")]
    [InlineData("Heatmap.NextYearCommand", "Texts.NextYear", "&#x203A;")]
    public void Year_buttons_look_like_the_calendar_month_buttons(string command, string description, string symbol)
    {
        var button = Assert.Single(Elements("Button"), b => (string?)b.Attribute("Command") == $"{{Binding {command}}}");

        // カレンダーと同じ形（48 以上の丸いボタン、押せないときは薄く）
        Assert.Equal("{StaticResource CalendarNavButton}", (string?)button.Attribute("Style"));
        Assert.Equal($"{{Binding {description}}}", (string?)button.Attribute("SemanticProperties.Description"));
        Assert.Contains($"Text=\"{symbol}\"", RepoFiles.ReadText(HeatmapXaml), StringComparison.Ordinal);
    }

    [Fact]
    public void Year_buttons_sit_in_a_row_with_the_year_title_and_summary()
    {
        var all = XDocument.Load(RepoFiles.PathOf(HeatmapXaml)).Descendants().ToList();
        var labels = all.Where(e => e.Name.LocalName == "Label").ToList();
        var title = Assert.Single(labels, l => (string?)l.Attribute("Text") == "{Binding YearTitle}");
        var summary = Assert.Single(labels, l => (string?)l.Attribute("Text") == "{Binding YearSummary}");
        var row = Assert.Single(all, g => g.Name.LocalName == "Grid" && g.Descendants().Contains(title));

        Assert.Equal("48,*,48", (string?)row.Attribute("ColumnDefinitions"));
        Assert.Contains(summary, row.Descendants());
        Assert.Equal(2, row.Elements().Count(e => e.Name.LocalName == "Button"));
    }

    [Fact]
    public void Year_row_is_below_the_heading_and_above_the_grid()
    {
        var xaml = RepoFiles.ReadText(HeatmapXaml);
        var heading = xaml.IndexOf("{Binding Texts.SectionTitle}", StringComparison.Ordinal);
        var year = xaml.IndexOf("{Binding YearTitle}", StringComparison.Ordinal);
        var grid = xaml.IndexOf("x:Name=\"GridScroll\"", StringComparison.Ordinal);

        Assert.True(heading >= 0 && year > heading && grid > year);
    }

    [Fact]
    public void Scroll_returns_to_the_start_position_when_the_year_changes()
    {
        var code = RepoFiles.ReadText(HeatmapCode);

        Assert.Contains("nameof(HeatmapLabels.Year)", code, StringComparison.Ordinal);
        Assert.Contains("_scrollAnchor.Reset()", code, StringComparison.Ordinal);
        Assert.Contains("nameof(HeatmapLabels.FocusColumn)", code, StringComparison.Ordinal);
        Assert.Contains("_labels.FocusColumn", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Future_days_are_drawn_faint()
    {
        var code = RepoFiles.ReadText(HeatmapCode);

        Assert.Contains("canvas.Alpha = (float)c.Opacity", code, StringComparison.Ordinal);
    }
}
