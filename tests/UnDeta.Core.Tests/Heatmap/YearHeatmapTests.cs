using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Heatmap;

/// <summary>
/// 直近1年のヒートマップ。reference/pwa/src/lib/heatmap.js の buildHeatmap と同じ仕様:
/// 今日を含む直近365日を、日曜始まりの週の列（7マス）に並べる。範囲外のマスは null。
/// 「出た」「ちょっと出た」以外（0、旧値 2、未知の値）は未記録。列の中に月の1日があればその月を見出しにする。
/// 加えて、読み上げ用に範囲内の「出た」「ちょっと出た」の日数を数える。
/// </summary>
public class YearHeatmapTests
{
    private static Dictionary<string, RecordStatus> R(params (string Key, RecordStatus Status)[] items) =>
        items.ToDictionary(x => x.Key, x => x.Status, StringComparer.Ordinal);

    private static IEnumerable<HeatmapDay> Days(YearHeatmap h) => h.Weeks.SelectMany(w => w).OfType<HeatmapDay>();

    [Fact]
    public void Covers_exactly_365_days_ending_today()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        Assert.Equal(365, YearHeatmap.DayCount);
        Assert.Equal("2026-11-27", h.End);
        Assert.Equal("2025-11-28", h.Start);
        Assert.Equal(new DateOnly(2025, 11, 28), h.StartDate);
        Assert.Equal(new DateOnly(2026, 11, 27), h.EndDate);
        var days = Days(h).ToList();
        Assert.Equal(365, days.Count);
        Assert.Equal("2025-11-28", days[0].Date);
        Assert.Equal("2026-11-27", days[^1].Date);
    }

    [Fact]
    public void Days_are_consecutive_in_column_major_order()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        var days = Days(h).ToList();
        for (var i = 1; i < days.Count; i++)
        {
            Assert.Equal(days[i - 1].DateOnly.AddDays(1), days[i].DateOnly);
        }
    }

    [Fact]
    public void Every_column_has_seven_cells_and_rows_match_day_of_week()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        Assert.All(h.Weeks, w => Assert.Equal(7, w.Count));
        foreach (var week in h.Weeks)
        {
            for (var i = 0; i < 7; i++)
            {
                if (week[i] is { } day)
                {
                    Assert.Equal((DayOfWeek)i, day.DateOnly.DayOfWeek);
                }
            }
        }
    }

    [Fact]
    public void Leading_and_trailing_cells_are_null()
    {
        // 2025-11-28 は金曜 → 先頭の列は日〜木の5つが null。2026-11-27 も金曜 → 最後の列は土曜だけ null
        var h = YearHeatmap.Build(R(), "2026-11-27");
        Assert.Equal(53, h.Weeks.Count);
        Assert.All(h.Weeks[0].Take(5), Assert.Null);
        Assert.Equal("2025-11-28", h.Weeks[0][5]!.Date);
        Assert.Equal("2026-11-27", h.Weeks[^1][5]!.Date);
        Assert.Null(h.Weeks[^1][6]);
    }

    [Fact]
    public void Today_on_saturday_fills_the_last_column()
    {
        // 2026-11-28 は土曜。開始 2025-11-29 も土曜 → 先頭の列は土曜だけ
        var h = YearHeatmap.Build(R(), "2026-11-28");
        Assert.All(h.Weeks[0].Take(6), Assert.Null);
        Assert.Equal("2025-11-29", h.Weeks[0][6]!.Date);
        Assert.Equal("2026-11-28", h.Weeks[^1][6]!.Date);
        Assert.Equal(53, h.Weeks.Count); // 土曜1マス + 364日 = 1列 + 52列
    }

    [Fact]
    public void Today_on_sunday_starts_a_new_column()
    {
        // 2026-11-29 は日曜。開始 2025-11-30 も日曜 → 先頭の列は空白なし、最後の列は今日だけ
        var h = YearHeatmap.Build(R(), "2026-11-29");
        Assert.Equal("2025-11-30", h.Weeks[0][0]!.Date);
        Assert.Equal("2026-11-29", h.Weeks[^1][0]!.Date);
        Assert.All(h.Weeks[^1].Skip(1), Assert.Null);
        Assert.Equal(53, h.Weeks.Count);
    }

    [Theory]
    [InlineData("2026-11-27")]
    [InlineData("2026-11-28")]
    [InlineData("2026-11-29")]
    [InlineData("2024-02-29")]
    [InlineData("2025-03-01")]
    [InlineData("2027-01-01")]
    [InlineData("2028-12-31")]
    public void Column_count_matches_js_loop(string today)
    {
        var h = YearHeatmap.Build(R(), today);
        var end = DateOnly.ParseExact(today, "yyyy-MM-dd");
        var start = end.AddDays(-364);
        var gridStart = start.AddDays(-(int)start.DayOfWeek);
        // JS: gridStart + w*7 + 6 >= end になった列で止める
        var expected = ((end.DayNumber - gridStart.DayNumber) / 7) + 1;
        Assert.Equal(expected, h.Weeks.Count);
        Assert.Equal(365, Days(h).Count());
        Assert.Equal(expected, h.MonthLabels.Count);
    }

    [Fact]
    public void Leap_year_range_still_has_365_days()
    {
        // 2024-02-29 を含む範囲（2023-12-31〜2024-12-29）
        var h = YearHeatmap.Build(R(), "2024-12-29");
        Assert.Equal("2023-12-31", h.Start);
        var days = Days(h).ToList();
        Assert.Equal(365, days.Count);
        Assert.Contains(days, d => d.Date == "2024-02-29");
    }

    [Fact]
    public void Statuses_are_mapped_and_unrecorded_values_become_none()
    {
        var h = YearHeatmap.Build(
            R(
                ("2026-11-01", RecordStatus.Done),
                ("2026-11-02", RecordStatus.Little),
                ("2026-11-03", RecordStatus.None),
                ("2026-11-04", (RecordStatus)2),
                ("2026-11-05", (RecordStatus)7)),
            "2026-11-27");
        var byDate = Days(h).ToDictionary(d => d.Date, StringComparer.Ordinal);
        Assert.Equal(RecordStatus.Done, byDate["2026-11-01"].Status);
        Assert.Equal(RecordStatus.Little, byDate["2026-11-02"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-03"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-04"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-05"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-06"].Status);
    }

    [Fact]
    public void Counts_only_records_inside_the_range()
    {
        var h = YearHeatmap.Build(
            R(
                ("2025-11-27", RecordStatus.Done), // 範囲の1日前
                ("2025-11-28", RecordStatus.Done), // 最初の日
                ("2026-06-01", RecordStatus.Little),
                ("2026-06-02", RecordStatus.Little),
                ("2026-06-03", (RecordStatus)2),
                ("2026-11-27", RecordStatus.Done), // 今日
                ("2026-11-28", RecordStatus.Done), // 未来
                ("2026-12-01", RecordStatus.Little)), // 未来
            "2026-11-27");
        Assert.Equal(2, h.DoneCount);
        Assert.Equal(2, h.LittleCount);
        Assert.Equal(4, h.RecordedCount);
        Assert.DoesNotContain(Days(h), d => d.Date == "2025-11-27" || d.Date == "2026-11-28");
    }

    [Fact]
    public void Empty_records_have_zero_counts()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        Assert.Equal(0, h.DoneCount);
        Assert.Equal(0, h.LittleCount);
        Assert.Equal(0, h.RecordedCount);
        Assert.All(Days(h), d => Assert.Equal(RecordStatus.None, d.Status));
    }

    [Fact]
    public void Today_flag_is_set_only_on_the_last_day()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        var today = Assert.Single(Days(h), d => d.IsToday);
        Assert.Equal("2026-11-27", today.Date);
    }

    [Fact]
    public void Month_labels_mark_columns_containing_the_first_of_a_month()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        for (var w = 0; w < h.Weeks.Count; w++)
        {
            var first = h.Weeks[w].OfType<HeatmapDay>().FirstOrDefault(d => d.DateOnly.Day == 1);
            Assert.Equal(first?.DateOnly.Month, h.MonthLabels[w]);
        }

        // 範囲内の月の1日は 2025-12-01〜2026-11-01 の12個
        Assert.Equal(new int?[] { 12, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, h.MonthLabels.Where(m => m is not null).ToArray());
        // 2025-12-01 は月曜 → 先頭の列（2025-11-23〜29）ではなく2列目
        Assert.Null(h.MonthLabels[0]);
        Assert.Equal(12, h.MonthLabels[1]);
    }

    [Fact]
    public void Month_label_is_set_when_start_is_the_first()
    {
        // 今日 2026-11-30 → 開始 2025-12-01（範囲内の1日）
        var h = YearHeatmap.Build(R(), "2026-11-30");
        Assert.Equal("2025-12-01", h.Start);
        Assert.Equal(12, h.MonthLabels[0]);
    }

    [Fact]
    public void Month_label_ignores_out_of_range_first()
    {
        // 今日 2026-12-31(木) → 開始 2026-01-01(木)。範囲前の 2025-12-28〜31 は null で、先頭の列は 1月
        var h = YearHeatmap.Build(R(), "2026-12-31");
        Assert.Equal(1, h.MonthLabels[0]);
        Assert.Equal(12, h.MonthLabels.Count(m => m is not null));
    }

    [Fact]
    public void DateOnly_overload_matches_string_overload()
    {
        var records = R(("2026-10-10", RecordStatus.Done), ("2026-10-11", RecordStatus.Little));
        var a = YearHeatmap.Build(records, "2026-11-27");
        var b = YearHeatmap.Build(records, new DateOnly(2026, 11, 27));
        Assert.Equal(a.Start, b.Start);
        Assert.Equal(a.Weeks.Count, b.Weeks.Count);
        Assert.Equal(Days(a).Select(d => (d.Date, d.Status)), Days(b).Select(d => (d.Date, d.Status)));
        Assert.Equal(a.MonthLabels, b.MonthLabels);
        Assert.Equal(a.DoneCount, b.DoneCount);
        Assert.Equal(a.LittleCount, b.LittleCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    [InlineData("2026/11/27")]
    [InlineData("２０２６-11-27")]
    public void Invalid_today_key_throws_format_exception_without_value(string key)
    {
        var ex = Assert.Throws<FormatException>(() => YearHeatmap.Build(R(), key));
        if (key.Length > 0)
        {
            Assert.DoesNotContain(key, ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => YearHeatmap.Build(null!, "2026-11-27"));
        Assert.Throws<FormatException>(() => YearHeatmap.Build(R(), (string)null!));
    }

    [Fact]
    public void Today_too_close_to_min_date_throws_out_of_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => YearHeatmap.Build(R(), new DateOnly(1, 6, 1)));
    }

    [Fact]
    public void Max_date_does_not_overflow()
    {
        // 9999-12-31 は金曜。グリッドの最後の土曜は表せないが、null として扱う
        var h = YearHeatmap.Build(R(("9999-12-31", RecordStatus.Done)), new DateOnly(9999, 12, 31));
        Assert.Equal("9999-12-31", h.Weeks[^1][5]!.Date);
        Assert.Null(h.Weeks[^1][6]);
        Assert.Equal(1, h.DoneCount);
    }

    [Fact]
    public void Collections_are_read_only()
    {
        var h = YearHeatmap.Build(R(), "2026-11-27");
        Assert.False(h.Weeks is IList<IReadOnlyList<HeatmapDay?>> { IsReadOnly: false });
        Assert.False(h.Weeks[0] is IList<HeatmapDay?> { IsReadOnly: false });
        Assert.False(h.MonthLabels is IList<int?> { IsReadOnly: false });
    }
}
