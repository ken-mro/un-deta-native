using System.Text.RegularExpressions;
using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// ヒートマップのマスの見た目と並べ方（PWA 版 styles.css の .heatmap-* / .legend-swatch と同じ）:
/// マス 14・すき間 3・角丸 3、「出た」＝Accent、「ちょっと出た」＝CellLittle、未記録＝CellNone、今日は文字色の 2px の外枠（1px 離す）。
/// 左に曜日の列、上に月の行を置き、マスの位置・全体の大きさは Core で計算する（App は描くだけ）。
/// </summary>
public sealed partial class HeatmapCellAppearanceTests
{
    [GeneratedRegex(@"--cell:\s*(\d+)px;\s*--cell-gap:\s*(\d+)px;")]
    private static partial Regex CellVars();

    [GeneratedRegex(@"\.heatmap-cell,\s*\.legend-swatch\s*\{[^}]*border-radius:\s*(\d+)px")]
    private static partial Regex CellRadius();

    [GeneratedRegex(@"\.heatmap-cell\.is-today\s*\{\s*outline:\s*(\d+)px solid var\(--text\);\s*outline-offset:\s*(\d+)px;")]
    private static partial Regex TodayOutlineCss();

    [Fact]
    public void Sizes_match_pwa_css()
    {
        var css = RepoFiles.ReadText("reference/pwa/styles.css");

        var vars = CellVars().Match(css);
        Assert.True(vars.Success);
        Assert.Equal(double.Parse(vars.Groups[1].Value), HeatmapCellAppearance.CellSize);
        Assert.Equal(double.Parse(vars.Groups[2].Value), HeatmapCellAppearance.Gap);

        var radius = CellRadius().Match(css);
        Assert.True(radius.Success);
        Assert.Equal(double.Parse(radius.Groups[1].Value), HeatmapCellAppearance.CornerRadius);

        var outline = TodayOutlineCss().Match(css);
        Assert.True(outline.Success);
        Assert.Equal(double.Parse(outline.Groups[1].Value), HeatmapCellAppearance.OutlineWidth);
        Assert.Equal(double.Parse(outline.Groups[2].Value), HeatmapCellAppearance.OutlineOffset);
    }

    [Theory]
    [InlineData(RecordStatus.Done, nameof(AppPalette.Accent))]
    [InlineData(RecordStatus.Little, nameof(AppPalette.CellLittle))]
    [InlineData(RecordStatus.None, nameof(AppPalette.CellNone))]
    public void Color_by_status_matches_pwa(RecordStatus status, string colorName)
    {
        Assert.Equal(colorName, HeatmapCellAppearance.ColorOf(status).Name);
    }

    [Fact]
    public void Unknown_status_is_shown_as_not_recorded()
    {
        Assert.Same(AppPalette.CellNone, HeatmapCellAppearance.ColorOf((RecordStatus)2));
        Assert.Same(AppPalette.CellNone, HeatmapCellAppearance.ColorOf((RecordStatus)99));
    }

    [Fact]
    public void Today_outline_and_labels_use_text_colors()
    {
        Assert.Same(AppPalette.Text, HeatmapCellAppearance.TodayOutline);
        Assert.Same(AppPalette.TextMuted, HeatmapCellAppearance.LabelColor);
    }

    [Fact]
    public void First_cell_is_after_weekday_column_and_month_row()
    {
        var (x, y) = HeatmapCellAppearance.CellOrigin(0, 0);

        Assert.Equal(HeatmapCellAppearance.Padding + HeatmapCellAppearance.WeekdayColumnWidth + HeatmapCellAppearance.Gap, x);
        Assert.Equal(HeatmapCellAppearance.Padding + HeatmapCellAppearance.MonthRowHeight + HeatmapCellAppearance.Gap, y);
    }

    [Fact]
    public void Cells_step_by_cell_size_plus_gap()
    {
        var (x0, y0) = HeatmapCellAppearance.CellOrigin(0, 0);
        var (x1, y6) = HeatmapCellAppearance.CellOrigin(1, 6);

        Assert.Equal(17, x1 - x0);
        Assert.Equal(17 * 6, y6 - y0);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 7)]
    public void CellOrigin_rejects_out_of_range(int column, int row)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HeatmapCellAppearance.CellOrigin(column, row));
    }

    [Theory]
    [InlineData(53)]
    [InlineData(54)]
    public void Size_fits_all_cells_with_today_outline(int columns)
    {
        var (x, y) = HeatmapCellAppearance.CellOrigin(columns - 1, 6);
        var outer = HeatmapCellAppearance.OutlineWidth + HeatmapCellAppearance.OutlineOffset;

        Assert.True(x + HeatmapCellAppearance.CellSize + outer <= HeatmapCellAppearance.Width(columns));
        Assert.True(y + HeatmapCellAppearance.CellSize + outer <= HeatmapCellAppearance.Height);
        Assert.Equal(y + HeatmapCellAppearance.CellSize + HeatmapCellAppearance.Padding, HeatmapCellAppearance.Height);
    }

    [Fact]
    public void Width_leaves_room_for_a_month_label_on_the_last_column()
    {
        // 今日が月の1日なら最後の列に月の見出しが出るので、右に見出しのぶんの余白をとる
        var (x, _) = HeatmapCellAppearance.CellOrigin(52, 0);

        Assert.True(HeatmapCellAppearance.Width(53) - x >= HeatmapCellAppearance.MonthLabelMinWidth);
    }

    [Fact]
    public void Width_rejects_non_positive_columns()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HeatmapCellAppearance.Width(0));
    }

    [Fact]
    public void Weekday_label_is_centered_on_its_row()
    {
        var (_, y) = HeatmapCellAppearance.CellOrigin(0, 3);

        Assert.Equal(y + (HeatmapCellAppearance.CellSize / 2), HeatmapCellAppearance.RowCenterY(3));
    }

    [Fact]
    public void Scroll_offset_shows_the_latest_week()
    {
        var width = HeatmapCellAppearance.Width(53);

        Assert.Equal(width - 300, HeatmapCellAppearance.ScrollOffsetToEnd(53, 300));
        Assert.Equal(0, HeatmapCellAppearance.ScrollOffsetToEnd(53, width + 10)); // 全部見えるならずらさない
        Assert.Equal(0, HeatmapCellAppearance.ScrollOffsetToEnd(53, 0));           // まだ大きさが決まっていない
    }

    [Fact]
    public void Future_days_are_faint()
    {
        // SPEC 5: 今年の今日より先の日は未来として薄く表示する（カレンダーの未来の日と同じ考え方）
        Assert.Equal(1, HeatmapCellAppearance.OpacityOf(isFuture: false));
        Assert.InRange(HeatmapCellAppearance.FutureOpacity, 0.2, 0.6);
        Assert.Equal(HeatmapCellAppearance.FutureOpacity, HeatmapCellAppearance.OpacityOf(isFuture: true));
    }
}
