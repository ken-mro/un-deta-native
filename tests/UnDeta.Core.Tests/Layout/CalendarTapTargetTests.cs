using System.Xml.Linq;
using UnDeta.Core.Layout;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// カレンダーのマスの押せる範囲（SPEC「機能」4: マスは 44pt（iOS）／48dp（Android）以上）。
/// 以前はマスのすき間 4 と今日の外枠の余白 3 が押せる範囲の外にあり、幅 390pt の iPhone でもボタンが約 36pt しかなかった。
/// すき間と外枠も押せる範囲に含め、一般的な端末の幅で 44pt / 48dp 以上になることと、見た目（マスの大きさ・すき間）が
/// 変わらないこと、App がその値を使うことを確かめる。
/// </summary>
public sealed class CalendarTapTargetTests
{
    private const string CalendarViewXaml = "src/UnDeta.App/Controls/CalendarView.xaml";
    private const string CalendarViewCode = "src/UnDeta.App/Controls/CalendarView.xaml.cs";
    private const string StylesXaml = "src/UnDeta.App/Resources/Styles/Styles.xaml";
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    [Fact]
    public void Grid_width_subtracts_the_page_padding_and_the_card_padding_and_stroke()
    {
        // 390 - 20*2 - (16+1)*2 = 316
        Assert.Equal(316, CalendarTapTarget.GridWidth(390));
    }

    [Fact]
    public void Tap_width_is_one_seventh_of_the_grid_because_the_gaps_are_inside_the_cells()
    {
        Assert.Equal(0, CalendarTapTarget.CellSpacing);
        Assert.Equal(CalendarTapTarget.GridWidth(390) / 7, CalendarTapTarget.TapWidth(390), 6);
    }

    [Theory]
    [InlineData(390)] // iPhone 12〜16
    [InlineData(393)] // iPhone 14 Pro〜16 Pro
    [InlineData(402)] // iPhone 17 Pro
    [InlineData(430)] // Pro Max / Plus
    public void Tap_width_is_at_least_44pt_on_common_iphones(double width)
    {
        Assert.True(CalendarTapTarget.TapWidth(width) >= CalendarTapTarget.IosMinimum,
            $"{width}pt: {CalendarTapTarget.TapWidth(width):F1}");
    }

    [Theory]
    [InlineData(411)] // Pixel 既定
    [InlineData(412)] // Galaxy S / Pixel Pro
    [InlineData(840)] // Expanded の2列（片側の列）
    [InlineData(1400)]
    public void Tap_width_is_at_least_48dp_on_common_android_phones_and_wide_windows(double width)
    {
        Assert.True(CalendarTapTarget.TapWidth(width) >= CalendarTapTarget.AndroidMinimum,
            $"{width}dp: {CalendarTapTarget.TapWidth(width):F1}");
    }

    [Fact]
    public void Expanded_uses_one_of_the_two_equal_columns()
    {
        // 840: (840 - 20*2 - 24) / 2 = 388 → 388 - 34 = 354
        Assert.Equal(354, CalendarTapTarget.GridWidth(840));
    }

    [Fact]
    public void Medium_uses_one_of_the_two_equal_columns_and_may_be_under_48dp()
    {
        // 2026-11-29 の改訂で Medium も2列。700: (700 - 20*2 - 24) / 2 = 318 → 318 - 34 = 284
        Assert.Equal(284, CalendarTapTarget.GridWidth(700));
        // SPEC: 2列で幅が 600〜840 のときはマスが 48dp を下回ってよい（高さは保つ）
        Assert.True(CalendarTapTarget.TapWidth(600) < CalendarTapTarget.AndroidMinimum);
        Assert.True(CalendarTapTarget.TapHeight >= CalendarTapTarget.AndroidMinimum);
    }

    [Fact]
    public void Tap_height_is_at_least_48_and_the_visible_cell_keeps_its_size_and_gap()
    {
        Assert.True(CalendarTapTarget.TapHeight >= CalendarTapTarget.AndroidMinimum);
        // 見た目のマス（塗り）は以前と同じ高さ 48、隣のマスとのすき間は PWA 版と同じ 4
        Assert.Equal(CalendarCellAppearance.MinimumHeight,
            CalendarTapTarget.TapHeight - 2 * (CalendarTapTarget.VisualInset + CalendarTapTarget.OutlineInset));
        Assert.Equal(CalendarCellAppearance.Gap, 2 * CalendarTapTarget.VisualInset);
        // 今日の外枠（太さ 2、1 離す）のぶん
        Assert.Equal(CalendarCellAppearance.OutlineWidth + 1, CalendarTapTarget.OutlineInset);
    }

    [Fact]
    public void Card_padding_and_stroke_match_the_card_style()
    {
        var card = XDocument.Parse(RepoFiles.ReadText(StylesXaml)).Descendants(Maui + "Style")
            .Single(s => (string?)s.Attribute(X + "Key") == "Card");
        string Setter(string property) => (string)card.Elements(Maui + "Setter")
            .Single(s => (string?)s.Attribute("Property") == property).Attribute("Value")!;

        Assert.Equal(CalendarTapTarget.CardPadding.ToString(System.Globalization.CultureInfo.InvariantCulture), Setter("Padding"));
        Assert.Equal(CalendarTapTarget.CardStroke.ToString(System.Globalization.CultureInfo.InvariantCulture), Setter("StrokeThickness"));
    }

    [Fact]
    public void Day_grid_and_weekday_grid_have_no_spacing_so_columns_line_up()
    {
        var doc = XDocument.Parse(RepoFiles.ReadText(CalendarViewXaml));
        foreach (var name in new[] { "DayGrid", "WeekdayGrid" })
        {
            var grid = doc.Descendants(Maui + "Grid").Single(g => (string?)g.Attribute(X + "Name") == name);
            Assert.Equal("0", (string?)grid.Attribute("ColumnSpacing"));
        }

        var days = doc.Descendants(Maui + "Grid").Single(g => (string?)g.Attribute(X + "Name") == "DayGrid");
        Assert.Equal("0", (string?)days.Attribute("RowSpacing"));
    }

    [Fact]
    public void Day_button_covers_the_whole_cell_and_the_look_is_drawn_inside_it()
    {
        var code = RepoFiles.ReadText(CalendarViewCode);
        // 押せる範囲（ボタン）はマス全体。見た目は内側に余白をとった Border で描く
        Assert.Contains("MinimumHeightRequest = CalendarTapTarget.TapHeight", code);
        Assert.Contains("Margin = new Thickness(CalendarTapTarget.VisualInset)", code);
        Assert.Contains("InputTransparent = true", code);
    }
}
