using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Heatmap;

/// <summary>
/// 1年（1月〜12月）ごとのヒートマップ（SPEC「機能」5 の改訂）。その年の 1月1日〜12月31日を、
/// 日曜始まりの週の列（7マス）に並べる。年の外のマスは null。今日より先の日は未来として印を付ける（薄く表示する）。
/// 「出た」「ちょっと出た」以外（0、旧値 2、未知の値）は未記録。列の中に月の1日があればその月を見出しにする。
/// 読み上げ・表示用に、その年の今日までの「出た」「ちょっと出た」の日数を数える。
/// （旧仕様の「今日を含む直近365日」のテストは、この仕様に合わせて改めた）
/// </summary>
public class YearHeatmapTests
{
    private static readonly DateOnly Today = new(2026, 11, 27); // 金曜

    private static Dictionary<string, RecordStatus> R(params (string Key, RecordStatus Status)[] items) =>
        items.ToDictionary(x => x.Key, x => x.Status, StringComparer.Ordinal);

    private static IEnumerable<HeatmapDay> Days(YearHeatmap h) => h.Weeks.SelectMany(w => w).OfType<HeatmapDay>();

    [Fact]
    public void Covers_january_first_to_december_thirty_first_of_the_year()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        Assert.Equal(2026, h.Year);
        Assert.Equal("2026-01-01", h.Start);
        Assert.Equal("2026-12-31", h.End);
        Assert.Equal(new DateOnly(2026, 1, 1), h.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), h.EndDate);
        var days = Days(h).ToList();
        Assert.Equal(365, days.Count);
        Assert.Equal("2026-01-01", days[0].Date);
        Assert.Equal("2026-12-31", days[^1].Date);
    }

    [Fact]
    public void Leap_year_has_366_days()
    {
        var h = YearHeatmap.Build(R(), 2024, Today);
        var days = Days(h).ToList();
        Assert.Equal(366, days.Count);
        Assert.Contains(days, d => d.Date == "2024-02-29");
        Assert.Equal("2024-12-31", days[^1].Date);
    }

    [Fact]
    public void Days_are_consecutive_in_column_major_order()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        var days = Days(h).ToList();
        for (var i = 1; i < days.Count; i++)
        {
            Assert.Equal(days[i - 1].DateOnly.AddDays(1), days[i].DateOnly);
        }
    }

    [Fact]
    public void Every_column_has_seven_cells_and_rows_match_day_of_week()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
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
    public void Leading_and_trailing_cells_outside_the_year_are_null()
    {
        // 2026-01-01 は木曜 → 先頭の列は日〜水の4つが null。2026-12-31 も木曜 → 最後の列は金・土が null
        var h = YearHeatmap.Build(R(), 2026, Today);
        Assert.Equal(53, h.Weeks.Count);
        Assert.All(h.Weeks[0].Take(4), Assert.Null);
        Assert.Equal("2026-01-01", h.Weeks[0][4]!.Date);
        Assert.Equal("2026-12-31", h.Weeks[^1][4]!.Date);
        Assert.Null(h.Weeks[^1][5]);
        Assert.Null(h.Weeks[^1][6]);
    }

    [Fact]
    public void Year_starting_on_sunday_has_no_leading_blanks()
    {
        // 2023-01-01 は日曜、2023-12-31 も日曜 → 最後の列は 12月31日だけ
        var h = YearHeatmap.Build(R(), 2023, Today);
        Assert.Equal("2023-01-01", h.Weeks[0][0]!.Date);
        Assert.Equal("2023-12-31", h.Weeks[^1][0]!.Date);
        Assert.All(h.Weeks[^1].Skip(1), Assert.Null);
        Assert.Equal(53, h.Weeks.Count);
    }

    [Fact]
    public void Leap_year_starting_on_saturday_needs_54_columns()
    {
        // 2028-01-01 は土曜、うるう年で 12月31日は日曜 → 1マス + 52週 + 1マス = 54列
        var h = YearHeatmap.Build(R(), 2028, Today);
        Assert.Equal(54, h.Weeks.Count);
        Assert.Equal("2028-01-01", h.Weeks[0][6]!.Date);
        Assert.Equal("2028-12-31", h.Weeks[^1][0]!.Date);
    }

    [Theory]
    [InlineData(2023)]
    [InlineData(2024)]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    [InlineData(2028)]
    public void Column_count_covers_the_year_from_its_first_sunday(int year)
    {
        var h = YearHeatmap.Build(R(), year, Today);
        var start = new DateOnly(year, 1, 1);
        var end = new DateOnly(year, 12, 31);
        var gridStart = start.AddDays(-(int)start.DayOfWeek);
        var expected = ((end.DayNumber - gridStart.DayNumber) / 7) + 1;
        Assert.Equal(expected, h.Weeks.Count);
        Assert.Equal(DateTime.IsLeapYear(year) ? 366 : 365, Days(h).Count());
        Assert.Equal(expected, h.MonthLabels.Count);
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
            2026,
            Today);
        var byDate = Days(h).ToDictionary(d => d.Date, StringComparer.Ordinal);
        Assert.Equal(RecordStatus.Done, byDate["2026-11-01"].Status);
        Assert.Equal(RecordStatus.Little, byDate["2026-11-02"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-03"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-04"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-05"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-06"].Status);
    }

    [Fact]
    public void Counts_only_records_of_the_year_up_to_today()
    {
        var h = YearHeatmap.Build(
            R(
                ("2025-12-31", RecordStatus.Done), // 前の年
                ("2026-01-01", RecordStatus.Done), // 最初の日
                ("2026-06-01", RecordStatus.Little),
                ("2026-06-02", RecordStatus.Little),
                ("2026-06-03", (RecordStatus)2),
                ("2026-11-27", RecordStatus.Done), // 今日
                ("2026-11-28", RecordStatus.Done), // 未来（時計を戻した場合など）は数えない
                ("2027-01-01", RecordStatus.Little)), // 次の年
            2026,
            Today);
        Assert.Equal(2, h.DoneCount);
        Assert.Equal(2, h.LittleCount);
        Assert.Equal(4, h.RecordedCount);
        Assert.DoesNotContain(Days(h), d => d.Date == "2025-12-31" || d.Date == "2027-01-01");
    }

    [Fact]
    public void Past_year_counts_the_whole_year()
    {
        var h = YearHeatmap.Build(
            R(("2024-01-01", RecordStatus.Done), ("2024-12-31", RecordStatus.Little), ("2025-01-01", RecordStatus.Done)),
            2024,
            Today);
        Assert.Equal(1, h.DoneCount);
        Assert.Equal(1, h.LittleCount);
    }

    [Fact]
    public void Empty_records_have_zero_counts()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        Assert.Equal(0, h.DoneCount);
        Assert.Equal(0, h.LittleCount);
        Assert.Equal(0, h.RecordedCount);
        Assert.All(Days(h), d => Assert.Equal(RecordStatus.None, d.Status));
    }

    [Fact]
    public void Today_flag_is_set_only_on_today()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        var today = Assert.Single(Days(h), d => d.IsToday);
        Assert.Equal("2026-11-27", today.Date);
    }

    [Fact]
    public void Past_year_has_no_today_and_no_future_days()
    {
        var h = YearHeatmap.Build(R(), 2025, Today);
        Assert.DoesNotContain(Days(h), d => d.IsToday);
        Assert.DoesNotContain(Days(h), d => d.IsFuture);
    }

    [Fact]
    public void Days_after_today_are_future()
    {
        // 今年の今日より先の日は未来（薄く表示する）。今日は未来ではない
        var h = YearHeatmap.Build(R(), 2026, Today);
        var days = Days(h).ToList();
        Assert.All(days.Where(d => d.DateOnly <= Today), d => Assert.False(d.IsFuture));
        Assert.All(days.Where(d => d.DateOnly > Today), d => Assert.True(d.IsFuture));
        Assert.Equal(34, days.Count(d => d.IsFuture)); // 11月28日〜12月31日
    }

    [Fact]
    public void Future_record_is_still_shown_on_its_cell()
    {
        // 時計を戻したときも記録は消えずにマスに出る（数えないだけ）
        var h = YearHeatmap.Build(R(("2026-12-01", RecordStatus.Done)), 2026, Today);
        var cell = Assert.Single(Days(h), d => d.Date == "2026-12-01");
        Assert.Equal(RecordStatus.Done, cell.Status);
        Assert.True(cell.IsFuture);
        Assert.Equal(0, h.DoneCount);
    }

    [Fact]
    public void Month_labels_mark_columns_containing_the_first_of_a_month()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        for (var w = 0; w < h.Weeks.Count; w++)
        {
            var first = h.Weeks[w].OfType<HeatmapDay>().FirstOrDefault(d => d.DateOnly.Day == 1);
            Assert.Equal(first?.DateOnly.Month, h.MonthLabels[w]);
        }

        // 1月〜12月の12個、1月は先頭の列
        Assert.Equal(new int?[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, h.MonthLabels.Where(m => m is not null).ToArray());
        Assert.Equal(1, h.MonthLabels[0]);
    }

    [Fact]
    public void String_overload_matches_date_overload()
    {
        var records = R(("2026-10-10", RecordStatus.Done), ("2026-10-11", RecordStatus.Little));
        var a = YearHeatmap.Build(records, 2026, "2026-11-27");
        var b = YearHeatmap.Build(records, 2026, Today);
        Assert.Equal(a.Start, b.Start);
        Assert.Equal(a.Weeks.Count, b.Weeks.Count);
        Assert.Equal(Days(a).Select(d => (d.Date, d.Status, d.IsFuture)), Days(b).Select(d => (d.Date, d.Status, d.IsFuture)));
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
        var ex = Assert.Throws<FormatException>(() => YearHeatmap.Build(R(), 2026, key));
        if (key.Length > 0)
        {
            Assert.DoesNotContain(key, ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => YearHeatmap.Build(null!, 2026, "2026-11-27"));
        Assert.Throws<ArgumentNullException>(() => YearHeatmap.Build(null!, 2026, Today));
        Assert.Throws<FormatException>(() => YearHeatmap.Build(R(), 2026, (string)null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10000)]
    public void Year_out_of_range_throws(int year)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => YearHeatmap.Build(R(), year, Today));
    }

    [Fact]
    public void Min_year_does_not_underflow()
    {
        // 0001-01-01 は月曜。グリッドの最初の日曜は表せないが、null として扱う
        var h = YearHeatmap.Build(R(("0001-01-01", RecordStatus.Done)), 1, Today);
        Assert.Null(h.Weeks[0][0]);
        Assert.Equal("0001-01-01", h.Weeks[0][1]!.Date);
        Assert.Equal(1, h.DoneCount);
    }

    [Fact]
    public void Max_year_does_not_overflow()
    {
        // 9999-12-31 は金曜。グリッドの最後の土曜は表せないが、null として扱う
        var h = YearHeatmap.Build(R(("9999-12-31", RecordStatus.Done)), 9999, new DateOnly(9999, 12, 31));
        Assert.Equal("9999-12-31", h.Weeks[^1][5]!.Date);
        Assert.Null(h.Weeks[^1][6]);
        Assert.Equal(1, h.DoneCount);
        Assert.True(h.Weeks[^1][5]!.IsToday);
    }

    [Fact]
    public void Collections_are_read_only()
    {
        var h = YearHeatmap.Build(R(), 2026, Today);
        Assert.False(h.Weeks is IList<IReadOnlyList<HeatmapDay?>> { IsReadOnly: false });
        Assert.False(h.Weeks[0] is IList<HeatmapDay?> { IsReadOnly: false });
        Assert.False(h.MonthLabels is IList<int?> { IsReadOnly: false });
    }
}
