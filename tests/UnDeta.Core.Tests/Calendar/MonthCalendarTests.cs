using UnDeta.Core.Calendar;
using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Calendar;

/// <summary>
/// 月のカレンダー。reference/pwa/src/lib/month-calendar.js の buildMonthCalendar と同じ仕様:
/// 日曜始まりの週の行、前後は空白（null）、「出た」「ちょっと出た」以外は未記録、今日・未来、
/// 今日までの「出た」「ちょっと出た」日数、今月より先には進めない。
/// </summary>
public class MonthCalendarTests
{
    private static Dictionary<string, RecordStatus> R(params (string Key, RecordStatus Status)[] items) =>
        items.ToDictionary(x => x.Key, x => x.Status, StringComparer.Ordinal);

    private static IEnumerable<CalendarDay> Days(MonthCalendar c) => c.Weeks.SelectMany(w => w).OfType<CalendarDay>();

    [Fact]
    public void November_2026_starts_on_sunday_and_has_five_weeks()
    {
        // 2026-11-01 は日曜
        var c = MonthCalendar.Build(R(), "2026-11", "2026-11-27");
        Assert.Equal(2026, c.Year);
        Assert.Equal(11, c.Month);
        Assert.Equal("2026-11", c.MonthKey);
        Assert.Equal(5, c.Weeks.Count);
        Assert.All(c.Weeks, w => Assert.Equal(7, w.Count));
        Assert.Equal("2026-11-01", c.Weeks[0][0]!.Date);
        Assert.Equal(1, c.Weeks[0][0]!.Day);
        // 30日は月曜 → 最終週は 29(日), 30(月), 残り5つが空白
        Assert.Equal("2026-11-29", c.Weeks[4][0]!.Date);
        Assert.Equal("2026-11-30", c.Weeks[4][1]!.Date);
        Assert.All(c.Weeks[4].Skip(2), Assert.Null);
    }

    [Fact]
    public void Leading_blanks_match_day_of_week()
    {
        // 2026-10-01 は木曜 → 先頭に空白4つ
        var c = MonthCalendar.Build(R(), "2026-10", "2026-11-27");
        Assert.All(c.Weeks[0].Take(4), Assert.Null);
        Assert.Equal("2026-10-01", c.Weeks[0][4]!.Date);
        Assert.Equal(DayOfWeek.Thursday, c.Weeks[0][4]!.DateOnly.DayOfWeek);
    }

    [Fact]
    public void Every_cell_column_matches_its_day_of_week()
    {
        var c = MonthCalendar.Build(R(), "2026-08", "2026-11-27");
        foreach (var week in c.Weeks)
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
    public void February_2026_fits_exactly_four_weeks()
    {
        // 2026-02-01 は日曜、28日まで
        var c = MonthCalendar.Build(R(), "2026-02", "2026-11-27");
        Assert.Equal(4, c.Weeks.Count);
        Assert.DoesNotContain(c.Weeks.SelectMany(w => w), d => d is null);
        Assert.Equal(28, Days(c).Count());
    }

    [Fact]
    public void Leap_february_has_29_days()
    {
        var c = MonthCalendar.Build(R(), "2024-02", "2026-11-27");
        Assert.Equal(29, Days(c).Count());
        Assert.Equal("2024-02-29", Days(c).Last().Date);
        // 2024-02-01 は木曜
        Assert.All(c.Weeks[0].Take(4), Assert.Null);
    }

    [Fact]
    public void Non_leap_century_february_has_28_days()
    {
        var c = MonthCalendar.Build(R(), "1900-02", "2026-11-27");
        Assert.Equal(28, Days(c).Count());
    }

    [Fact]
    public void Six_week_month()
    {
        // 2026-08-01 は土曜、31日まで → 6週
        var c = MonthCalendar.Build(R(), "2026-08", "2026-11-27");
        Assert.Equal(6, c.Weeks.Count);
        Assert.Equal("2026-08-01", c.Weeks[0][6]!.Date);
        Assert.Equal("2026-08-31", c.Weeks[5][1]!.Date);
    }

    [Fact]
    public void Days_are_sequential()
    {
        var c = MonthCalendar.Build(R(), "2026-12", "2026-11-27");
        Assert.Equal(Enumerable.Range(1, 31), Days(c).Select(d => d.Day));
    }

    [Fact]
    public void Status_today_and_future_flags()
    {
        var records = R(
            ("2026-11-03", RecordStatus.Done),
            ("2026-11-05", RecordStatus.Little),
            ("2026-11-27", RecordStatus.Done));
        var c = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        var byDate = Days(c).ToDictionary(d => d.Date);
        Assert.Equal(RecordStatus.Done, byDate["2026-11-03"].Status);
        Assert.Equal(RecordStatus.Little, byDate["2026-11-05"].Status);
        Assert.Equal(RecordStatus.None, byDate["2026-11-04"].Status);
        Assert.True(byDate["2026-11-27"].IsToday);
        Assert.False(byDate["2026-11-27"].IsFuture);
        Assert.Single(Days(c), d => d.IsToday);
        Assert.False(byDate["2026-11-26"].IsFuture);
        Assert.True(byDate["2026-11-28"].IsFuture);
        Assert.True(byDate["2026-11-30"].IsFuture);
        Assert.Equal(27, Days(c).Count(d => !d.IsFuture));
    }

    [Fact]
    public void Counts_done_and_little_separately()
    {
        var records = R(
            ("2026-11-01", RecordStatus.Done),
            ("2026-11-02", RecordStatus.Done),
            ("2026-11-10", RecordStatus.Little),
            ("2026-11-27", RecordStatus.Done),
            ("2026-10-31", RecordStatus.Done), // 前月
            ("2026-12-01", RecordStatus.Little)); // 翌月
        var c = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        Assert.Equal(3, c.DoneCount);
        Assert.Equal(1, c.LittleCount);
    }

    [Fact]
    public void Future_records_are_shown_but_not_counted()
    {
        var records = R(("2026-11-28", RecordStatus.Done), ("2026-11-29", RecordStatus.Little));
        var c = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        var byDate = Days(c).ToDictionary(d => d.Date);
        Assert.Equal(RecordStatus.Done, byDate["2026-11-28"].Status);
        Assert.Equal(RecordStatus.Little, byDate["2026-11-29"].Status);
        Assert.Equal(0, c.DoneCount);
        Assert.Equal(0, c.LittleCount);
    }

    [Fact]
    public void None_legacy_2_and_unknown_values_are_unrecorded()
    {
        var records = R(
            ("2026-11-01", RecordStatus.None),
            ("2026-11-02", (RecordStatus)2),
            ("2026-11-03", (RecordStatus)99));
        var c = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        Assert.All(Days(c), d => Assert.Equal(RecordStatus.None, d.Status));
        Assert.Equal(0, c.DoneCount);
        Assert.Equal(0, c.LittleCount);
    }

    [Fact]
    public void Invalid_keys_outside_the_month_are_ignored()
    {
        var records = R(("garbage", RecordStatus.Done), ("2026-11-03", RecordStatus.Done));
        var c = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        Assert.Equal(1, c.DoneCount);
    }

    [Fact]
    public void Past_month_counts_all_days_and_has_no_today()
    {
        var records = R(("2026-10-01", RecordStatus.Done), ("2026-10-31", RecordStatus.Little));
        var c = MonthCalendar.Build(records, "2026-10", "2026-11-27");
        Assert.DoesNotContain(Days(c), d => d.IsToday || d.IsFuture);
        Assert.Equal(1, c.DoneCount);
        Assert.Equal(1, c.LittleCount);
    }

    [Fact]
    public void Future_month_is_all_future()
    {
        var c = MonthCalendar.Build(R(("2026-12-01", RecordStatus.Done)), "2026-12", "2026-11-27");
        Assert.All(Days(c), d => Assert.True(d.IsFuture));
        Assert.Equal(0, c.DoneCount);
        Assert.False(c.CanGoNext);
    }

    [Theory]
    [InlineData("2026-11", "2026-11-27", false)] // 今月
    [InlineData("2026-10", "2026-11-27", true)]
    [InlineData("2025-11", "2026-11-27", true)]
    [InlineData("2026-12", "2026-11-27", false)]
    [InlineData("2026-12", "2027-01-01", true)] // 年跨ぎ
    [InlineData("2027-01", "2027-01-01", false)]
    public void CanGoNext_only_before_this_month(string monthKey, string todayKey, bool expected) =>
        Assert.Equal(expected, MonthCalendar.Build(R(), monthKey, todayKey).CanGoNext);

    [Fact]
    public void CanGoPrev_is_true_except_at_the_minimum_month()
    {
        Assert.True(MonthCalendar.Build(R(), "2026-11", "2026-11-27").CanGoPrev);
        Assert.True(MonthCalendar.Build(R(), "2000-01", "2026-11-27").CanGoPrev);
        Assert.False(MonthCalendar.Build(R(), "0001-01", "2026-11-27").CanGoPrev);
    }

    [Fact]
    public void Today_on_the_first_and_last_day_of_month()
    {
        var first = MonthCalendar.Build(R(("2026-12-01", RecordStatus.Done)), "2026-12", "2026-12-01");
        Assert.True(Days(first).First().IsToday);
        Assert.Equal(30, Days(first).Count(d => d.IsFuture));
        Assert.Equal(1, first.DoneCount);

        var last = MonthCalendar.Build(R(), "2026-12", "2026-12-31");
        Assert.True(Days(last).Last().IsToday);
        Assert.DoesNotContain(Days(last), d => d.IsFuture);
    }

    [Fact]
    public void DateOnly_overload_matches_string_overload()
    {
        var records = R(("2026-11-03", RecordStatus.Done), ("2026-11-27", RecordStatus.Little));
        var a = MonthCalendar.Build(records, "2026-11", "2026-11-27");
        var b = MonthCalendar.Build(records, 2026, 11, new DateOnly(2026, 11, 27));
        Assert.Equal(a.MonthKey, b.MonthKey);
        Assert.Equal(a.DoneCount, b.DoneCount);
        Assert.Equal(a.LittleCount, b.LittleCount);
        Assert.Equal(a.CanGoNext, b.CanGoNext);
        Assert.Equal(a.Weeks.SelectMany(w => w), b.Weeks.SelectMany(w => w));
    }

    [Fact]
    public void ForToday_builds_this_month()
    {
        var c = MonthCalendar.ForToday(R(), new DateOnly(2026, 11, 27));
        Assert.Equal("2026-11", c.MonthKey);
        Assert.False(c.CanGoNext);
    }

    [Theory]
    [InlineData("2026-13", "2026-11-27")]
    [InlineData("2026-11", "2026-11-31")]
    [InlineData("2026-11", "")]
    public void Invalid_keys_throw_format_exception_without_value(string monthKey, string todayKey)
    {
        var ex = Assert.Throws<FormatException>(() => MonthCalendar.Build(R(), monthKey, todayKey));
        Assert.DoesNotContain(monthKey, ex.Message);
        if (todayKey.Length > 0)
        {
            Assert.DoesNotContain(todayKey, ex.Message);
        }
    }

    [Fact]
    public void Out_of_range_month_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MonthCalendar.Build(R(), 2026, 13, new DateOnly(2026, 11, 27)));
        Assert.Throws<ArgumentOutOfRangeException>(() => MonthCalendar.Build(R(), 0, 1, new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Null_records_throw()
    {
        Assert.Throws<ArgumentNullException>(() => MonthCalendar.Build(null!, "2026-11", "2026-11-27"));
    }

    [Fact]
    public void Weeks_cannot_be_modified()
    {
        var c = MonthCalendar.Build(R(), "2026-11", "2026-11-27");
        Assert.IsNotType<List<IReadOnlyList<CalendarDay?>>>(c.Weeks);
        Assert.IsNotType<CalendarDay?[]>(c.Weeks[0]);
    }

    [Fact]
    public void Maximum_month_builds()
    {
        var c = MonthCalendar.Build(R(), "9999-12", "2026-11-27");
        Assert.Equal("9999-12-31", Days(c).Last().Date);
        Assert.False(c.CanGoNext);
    }
}
