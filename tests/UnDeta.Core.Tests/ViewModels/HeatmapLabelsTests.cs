using System.ComponentModel;
using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Theme;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// ヒートマップの欄に出す文字とマス（SPEC「機能」5 の改訂）: 見出し・説明（見るだけ）、年の見出し「YYYY年」と
/// その年の「出た N日（ちょっと M日）」、‹ › の読み上げ、月の見出し（列）、曜日（行）、
/// 1月〜12月のマスの位置と状態・今日・未来（薄く）、凡例「出た」「ちょっと出た」「未記録」、読み上げのまとめ。
/// （旧仕様の「直近365日」のテストは、この仕様に合わせて改めた）
/// 文言そのものは App が resx から作って <see cref="HeatmapSectionTexts"/> で渡す。
/// </summary>
public sealed class HeatmapLabelsTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27); // 金曜

    private static readonly HeatmapTexts SummaryTexts = new((year, done, little) => $"summary:{year}:{done}/{little}");

    internal static HeatmapSectionTexts Texts { get; } = new()
    {
        SectionTitle = "history",
        Hint = "hint",
        InfoButton = "info-button",
        MonthLabel = m => $"m{m}",
        WeekdayLabels = ["", "mo", "", "we", "", "fr", ""],
        LegendDone = "done",
        LegendLittle = "little",
        LegendNone = "none",
        StorageError = "storage-error",
        YearTitle = y => $"y{y}",
        YearSummary = (d, l) => $"done {d} little {l}",
        PreviousYear = "previous-year",
        NextYear = "next-year",
    };

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public HeatmapLabelsTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private (HeatmapViewModel Heatmap, HeatmapLabels Labels) Create()
    {
        var heatmap = new HeatmapViewModel(_repo, _clock, SummaryTexts);
        var labels = new HeatmapLabels(heatmap, Texts);
        heatmap.Refresh();
        return (heatmap, labels);
    }

    private static List<string> TrackChanges(INotifyPropertyChanged o)
    {
        var names = new List<string>();
        o.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    private static HeatmapCell CellOf(HeatmapLabels labels, DateOnly date) => labels.Cells.Single(c => c.Date == date);

    // ---- 文言 ----

    [Fact]
    public void Constructor_rejects_null()
    {
        var heatmap = new HeatmapViewModel(_repo, _clock, SummaryTexts);
        Assert.Throws<ArgumentNullException>(() => new HeatmapLabels(null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new HeatmapLabels(heatmap, null!));
    }

    [Fact]
    public void Texts_reject_null_values()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { SectionTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { Hint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { MonthLabel = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { WeekdayLabels = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { LegendDone = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { LegendLittle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { LegendNone = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { StorageError = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { YearTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { YearSummary = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PreviousYear = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { NextYear = null! });
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void Weekday_labels_must_be_seven(int count)
    {
        Assert.Throws<ArgumentException>(() => Texts with { WeekdayLabels = Enumerable.Repeat("x", count).ToArray() });
    }

    [Fact]
    public void Weekday_labels_reject_null_entries_and_are_copied()
    {
        Assert.Throws<ArgumentException>(() => Texts with { WeekdayLabels = ["", "mo", null!, "we", "", "fr", ""] });

        var source = new[] { "a", "b", "c", "d", "e", "f", "g" };
        var texts = Texts with { WeekdayLabels = source };
        source[0] = "changed";

        Assert.Equal("a", texts.WeekdayLabels[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)texts.WeekdayLabels)[0] = "x");
    }

    [Fact]
    public void Exposes_heatmap_and_texts_for_binding()
    {
        var (heatmap, labels) = Create();

        Assert.Same(heatmap, labels.Heatmap);
        Assert.Same(Texts, labels.Texts);
        Assert.Equal(["", "mo", "", "we", "", "fr", ""], labels.WeekdayLabels);
    }

    // ---- マス ----

    [Fact]
    public void Cells_cover_the_whole_year_in_sunday_first_columns()
    {
        var (heatmap, labels) = Create();

        Assert.Equal(365, labels.Cells.Count);
        Assert.Equal(heatmap.Weeks.Count, labels.ColumnCount);

        // 1月1日（2026-01-01、木曜）は最初の列の 4 行目、12月31日（木曜）は最後の列の 4 行目
        var first = CellOf(labels, new DateOnly(2026, 1, 1));
        Assert.Equal((0, 4), (first.Column, first.Row));
        var last = CellOf(labels, new DateOnly(2026, 12, 31));
        Assert.Equal((labels.ColumnCount - 1, 4), (last.Column, last.Row));

        // 今日（11月27日、金曜）は 5 行目
        var today = CellOf(labels, Day);
        Assert.Equal(5, today.Row);
        Assert.True(today.IsToday);
        Assert.Single(labels.Cells, c => c.IsToday);
    }

    [Fact]
    public void Future_cells_are_marked_and_faint()
    {
        var (_, labels) = Create();

        var tomorrow = CellOf(labels, Day.AddDays(1));
        Assert.True(tomorrow.IsFuture);
        Assert.Equal(HeatmapCellAppearance.FutureOpacity, tomorrow.Opacity);
        var today = CellOf(labels, Day);
        Assert.False(today.IsFuture);
        Assert.Equal(1, today.Opacity);
        Assert.Equal(34, labels.Cells.Count(c => c.IsFuture));
    }

    [Fact]
    public void Cells_are_in_date_order_without_gaps()
    {
        var (_, labels) = Create();

        var dates = labels.Cells.Select(c => c.Date).ToList();
        Assert.Equal(Enumerable.Range(0, 365).Select(i => new DateOnly(2026, 1, 1).AddDays(i)), dates);
        Assert.All(labels.Cells, c => Assert.Equal((int)c.Date.DayOfWeek, c.Row));
    }

    [Fact]
    public void Cell_status_follows_records()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-3), RecordStatus.Little);

        var (_, labels) = Create();

        Assert.Equal(RecordStatus.Done, CellOf(labels, Day).Status);
        Assert.Equal(RecordStatus.Little, CellOf(labels, Day.AddDays(-3)).Status);
        Assert.Equal(RecordStatus.None, CellOf(labels, Day.AddDays(-1)).Status);
    }

    // ---- 月の見出し ----

    [Fact]
    public void Month_headers_are_on_columns_with_the_first_day_of_a_month()
    {
        var (heatmap, labels) = Create();

        // 1月〜12月の 12 か月（1月は最初の列）
        Assert.Equal(12, labels.MonthHeaders.Count);
        Assert.Equal(0, labels.MonthHeaders[0].Column);
        Assert.Equal(["m1", "m2", "m3", "m4", "m5", "m6", "m7", "m8", "m9", "m10", "m11", "m12"],
            labels.MonthHeaders.Select(h => h.Text));
        foreach (var header in labels.MonthHeaders)
        {
            Assert.NotNull(heatmap.MonthLabels[header.Column]);
            Assert.Contains(labels.Cells, c => c.Column == header.Column && c.Date.Day == 1);
        }

        // 列は増えていく
        Assert.Equal(labels.MonthHeaders.Select(h => h.Column).Order(), labels.MonthHeaders.Select(h => h.Column));
    }

    // ---- 凡例・読み上げ ----

    [Fact]
    public void Legend_is_done_little_none_with_colors()
    {
        var (_, labels) = Create();

        Assert.Equal(
            [(RecordStatus.Done, "done"), (RecordStatus.Little, "little"), (RecordStatus.None, "none")],
            labels.Legend.Select(l => (l.Status, l.Text)));
        Assert.Equal(
            [AppPalette.Accent, AppPalette.CellLittle, AppPalette.CellNone],
            labels.Legend.Select(l => l.Color));
    }

    [Fact]
    public void Accessible_summary_relays_the_view_model()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-1), RecordStatus.Little);

        var (heatmap, labels) = Create();

        Assert.Equal("summary:2026:1/1", labels.AccessibleSummary);
        Assert.Equal(heatmap.AccessibleSummary, labels.AccessibleSummary);
    }

    [Fact]
    public void Grid_width_fits_the_columns()
    {
        var (_, labels) = Create();

        Assert.Equal(HeatmapCellAppearance.Width(labels.ColumnCount), labels.GridWidth);
        Assert.Equal(HeatmapCellAppearance.Height, labels.GridHeight);
    }

    // ---- 変化の通知 ----

    [Fact]
    public void Record_change_updates_cells_and_summary_and_notifies()
    {
        var (heatmap, labels) = Create();
        var changes = TrackChanges(labels);

        _repo.Set(Day.AddDays(-2), RecordStatus.Done);
        heatmap.Refresh();

        Assert.Equal(RecordStatus.Done, CellOf(labels, Day.AddDays(-2)).Status);
        Assert.Equal("summary:2026:1/0", labels.AccessibleSummary);
        Assert.Contains(nameof(HeatmapLabels.Cells), changes);
        Assert.Contains(nameof(HeatmapLabels.AccessibleSummary), changes);
    }

    [Fact]
    public void Date_change_moves_today_and_focus_column()
    {
        var (heatmap, labels) = Create();
        var before = labels.FocusColumn;
        var changes = TrackChanges(labels);
        _clock.Advance(TimeSpan.FromDays(2)); // 日曜（次の週の列）

        Assert.True(heatmap.RefreshIfDateChanged());

        var today = CellOf(labels, Day.AddDays(2));
        Assert.True(today.IsToday);
        Assert.False(today.IsFuture);
        Assert.False(CellOf(labels, Day.AddDays(1)).IsFuture);
        Assert.Equal(0, today.Row);
        Assert.Equal(today.Column, labels.FocusColumn);
        Assert.Equal(before + 1, labels.FocusColumn);
        Assert.Contains(nameof(HeatmapLabels.FocusColumn), changes);
        Assert.Equal(365, labels.Cells.Count);
    }

    // ---- 年の見出し・まとめ・切り替え ----

    [Fact]
    public void Year_title_and_summary_follow_the_shown_year()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-1), RecordStatus.Done);
        _repo.Set(Day.AddDays(-2), RecordStatus.Little);
        _repo.Set(new DateOnly(2025, 4, 4), RecordStatus.Little);

        var (heatmap, labels) = Create();

        Assert.Equal("y2026", labels.YearTitle);
        Assert.Equal("done 2 little 1", labels.YearSummary);
        Assert.Equal(2026, labels.Year);

        var changes = TrackChanges(labels);
        heatmap.PreviousYearCommand.Execute(null);

        Assert.Equal("y2025", labels.YearTitle);
        Assert.Equal("done 0 little 1", labels.YearSummary);
        Assert.Equal("summary:2025:0/1", labels.AccessibleSummary);
        Assert.Equal(2025, labels.Year);
        Assert.Contains(nameof(HeatmapLabels.YearTitle), changes);
        Assert.Contains(nameof(HeatmapLabels.YearSummary), changes);
        Assert.Contains(nameof(HeatmapLabels.Year), changes);
        Assert.Contains(nameof(HeatmapLabels.Cells), changes);
        Assert.All(labels.Cells, c => Assert.Equal(2025, c.Date.Year));
    }

    [Fact]
    public void Focus_column_is_todays_column_only_in_the_current_year()
    {
        // 横スクロールの最初の位置: 今年は今日が見えるように、過去の年は1月から（HeatmapScrollAnchor が使う）
        _repo.Set(new DateOnly(2025, 4, 4), RecordStatus.Little);
        var (heatmap, labels) = Create();

        Assert.Equal(CellOf(labels, Day).Column, labels.FocusColumn);

        heatmap.PreviousYearCommand.Execute(null);
        Assert.Null(labels.FocusColumn);

        heatmap.NextYearCommand.Execute(null);
        Assert.Equal(CellOf(labels, Day).Column, labels.FocusColumn);
    }

    [Fact]
    public void Unchanged_refresh_does_not_notify_grid()
    {
        var (heatmap, labels) = Create();
        var changes = TrackChanges(labels);

        heatmap.Refresh();

        Assert.DoesNotContain(nameof(HeatmapLabels.AccessibleSummary), changes);
        Assert.DoesNotContain(nameof(HeatmapLabels.ColumnCount), changes);
        Assert.DoesNotContain(nameof(HeatmapLabels.GridWidth), changes);
        Assert.DoesNotContain(nameof(HeatmapLabels.YearTitle), changes);
        Assert.DoesNotContain(nameof(HeatmapLabels.YearSummary), changes);
        Assert.DoesNotContain(nameof(HeatmapLabels.FocusColumn), changes);
    }

    [Fact]
    public void Dispose_stops_following_the_view_model()
    {
        var (heatmap, labels) = Create();
        labels.Dispose();
        labels.Dispose(); // 2回目は何もしない
        var changes = TrackChanges(labels);

        _repo.Set(Day, RecordStatus.Done);
        heatmap.Refresh();

        Assert.Empty(changes);
        Assert.Equal(RecordStatus.None, CellOf(labels, Day).Status);
    }
}
