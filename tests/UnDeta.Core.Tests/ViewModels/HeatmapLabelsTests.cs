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
/// ヒートマップの欄に出す文字とマス（SPEC「機能」5）: 見出し・説明（見るだけ）、月の見出し（列）、曜日（行）、
/// 365 マスの位置と状態・今日、凡例「出た」「ちょっと出た」「未記録」、読み上げのまとめ。
/// 文言そのものは App が resx から作って <see cref="HeatmapSectionTexts"/> で渡す。
/// </summary>
public sealed class HeatmapLabelsTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27); // 金曜

    private static readonly HeatmapTexts SummaryTexts = new((done, little) => $"summary:{done}/{little}");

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
    public void Cells_cover_the_last_365_days_in_sunday_first_columns()
    {
        var (heatmap, labels) = Create();

        Assert.Equal(YearHeatmap.DayCount, labels.Cells.Count);
        Assert.Equal(heatmap.Weeks.Count, labels.ColumnCount);

        // 範囲の最初の日（2025-11-28、金曜）は最初の列の 5 行目
        var first = CellOf(labels, Day.AddDays(-364));
        Assert.Equal((0, 5), (first.Column, first.Row));

        // 今日（金曜）は最後の列の 5 行目
        var today = CellOf(labels, Day);
        Assert.Equal((labels.ColumnCount - 1, 5), (today.Column, today.Row));
        Assert.True(today.IsToday);
        Assert.Single(labels.Cells, c => c.IsToday);
    }

    [Fact]
    public void Cells_are_in_date_order_without_gaps()
    {
        var (_, labels) = Create();

        var dates = labels.Cells.Select(c => c.Date).ToList();
        Assert.Equal(Enumerable.Range(0, YearHeatmap.DayCount).Select(i => Day.AddDays(-364 + i)), dates);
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

        // 2025-12-01 〜 2026-11-01 の 12 か月
        Assert.Equal(12, labels.MonthHeaders.Count);
        Assert.Equal(["m12", "m1", "m2", "m3", "m4", "m5", "m6", "m7", "m8", "m9", "m10", "m11"],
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

        Assert.Equal("summary:1/1", labels.AccessibleSummary);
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
        Assert.Equal("summary:1/0", labels.AccessibleSummary);
        Assert.Contains(nameof(HeatmapLabels.Cells), changes);
        Assert.Contains(nameof(HeatmapLabels.AccessibleSummary), changes);
    }

    [Fact]
    public void Date_change_shifts_the_range()
    {
        var (heatmap, labels) = Create();
        _clock.Advance(TimeSpan.FromDays(2)); // 日曜

        Assert.True(heatmap.RefreshIfDateChanged());

        var today = CellOf(labels, Day.AddDays(2));
        Assert.True(today.IsToday);
        Assert.Equal((labels.ColumnCount - 1, 0), (today.Column, today.Row));
        Assert.DoesNotContain(labels.Cells, c => c.Date == Day.AddDays(-364));
        Assert.Equal(YearHeatmap.DayCount, labels.Cells.Count);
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
