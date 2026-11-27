using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Records;

/// <summary>
/// 「前回の『出た』から N日」。reference/pwa/src/lib/since.js の daysSinceLastDone と同じ仕様:
/// 基準日以前で最後の「出た」（「ちょっと出た」を含む）からの日数。一度もなければ null。
/// 表示用（ForDisplay）は、今日記録していれば（0日）・記録がなければ null。
/// </summary>
public class SinceLastDoneTests
{
    private static Dictionary<string, RecordStatus> R(params (string Key, RecordStatus Status)[] items) =>
        items.ToDictionary(x => x.Key, x => x.Status, StringComparer.Ordinal);

    [Fact]
    public void Empty_records_is_null()
    {
        Assert.Null(SinceLastDone.DaysSinceLastDone(R(), "2026-11-27"));
        Assert.Null(SinceLastDone.ForDisplay(R(), "2026-11-27"));
    }

    [Fact]
    public void Recorded_today_is_zero_and_hidden_for_display()
    {
        var records = R(("2026-11-27", RecordStatus.Done), ("2026-11-20", RecordStatus.Done));
        Assert.Equal(0, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.Null(SinceLastDone.ForDisplay(records, "2026-11-27"));
    }

    [Fact]
    public void Little_today_also_counts_as_recorded()
    {
        var records = R(("2026-11-27", RecordStatus.Little));
        Assert.Equal(0, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.Null(SinceLastDone.ForDisplay(records, "2026-11-27"));
    }

    [Fact]
    public void Yesterday_is_one_day()
    {
        var records = R(("2026-11-26", RecordStatus.Done));
        Assert.Equal(1, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.Equal(1, SinceLastDone.ForDisplay(records, "2026-11-27"));
    }

    [Fact]
    public void Uses_the_latest_record_not_the_first()
    {
        var records = R(
            ("2026-11-01", RecordStatus.Done),
            ("2026-11-24", RecordStatus.Done),
            ("2026-11-10", RecordStatus.Done));
        Assert.Equal(3, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
    }

    [Fact]
    public void Little_is_a_starting_point_too()
    {
        var records = R(("2026-11-20", RecordStatus.Done), ("2026-11-25", RecordStatus.Little));
        Assert.Equal(2, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
    }

    [Fact]
    public void None_status_is_ignored()
    {
        var records = R(("2026-11-20", RecordStatus.Done), ("2026-11-26", RecordStatus.None));
        Assert.Equal(7, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
    }

    [Fact]
    public void Legacy_and_unknown_values_are_ignored()
    {
        var records = R(
            ("2026-11-20", RecordStatus.Little),
            ("2026-11-25", (RecordStatus)2),
            ("2026-11-26", (RecordStatus)4));
        Assert.Equal(7, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
    }

    [Fact]
    public void Only_none_records_is_null()
    {
        var records = R(("2026-11-26", RecordStatus.None), ("2026-11-25", (RecordStatus)2));
        Assert.Null(SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.Null(SinceLastDone.ForDisplay(records, "2026-11-27"));
    }

    [Fact]
    public void Future_records_are_ignored()
    {
        var records = R(("2026-11-20", RecordStatus.Done), ("2026-11-28", RecordStatus.Done), ("2027-01-01", RecordStatus.Little));
        Assert.Equal(7, SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
    }

    [Fact]
    public void Only_future_records_is_null()
    {
        var records = R(("2026-11-28", RecordStatus.Done));
        Assert.Null(SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.Null(SinceLastDone.ForDisplay(records, "2026-11-27"));
    }

    [Theory]
    [InlineData("2026-12-31", "2027-01-01", 1)]   // 年跨ぎ
    [InlineData("2024-02-28", "2024-03-01", 2)]   // うるう年
    [InlineData("2023-02-28", "2023-03-01", 1)]   // 平年
    [InlineData("2025-11-27", "2026-11-27", 365)]
    [InlineData("2023-11-27", "2024-11-27", 366)]
    [InlineData("2026-03-07", "2026-03-09", 2)]   // 米国の夏時間開始を挟む
    [InlineData("2026-10-31", "2026-11-02", 2)]   // 米国の夏時間終了を挟む
    public void Counts_calendar_days(string last, string today, int expected)
    {
        var records = R((last, RecordStatus.Done));
        Assert.Equal(expected, SinceLastDone.DaysSinceLastDone(records, today));
        Assert.Equal(expected, SinceLastDone.ForDisplay(records, today));
    }

    [Fact]
    public void Accepts_DateOnly_today()
    {
        var records = R(("2026-11-25", RecordStatus.Done));
        Assert.Equal(2, SinceLastDone.DaysSinceLastDone(records, new DateOnly(2026, 11, 27)));
        Assert.Equal(2, SinceLastDone.ForDisplay(records, new DateOnly(2026, 11, 27)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    [InlineData("2026/11/27")]
    [InlineData("2026-11-27\n")]
    public void Invalid_today_key_throws_without_value_in_message(string today)
    {
        var ex = Assert.Throws<FormatException>(() => SinceLastDone.DaysSinceLastDone(R(), today));
        if (today.Length > 0)
        {
            Assert.DoesNotContain(today.TrimEnd('\n'), ex.Message);
        }
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => SinceLastDone.DaysSinceLastDone(null!, "2026-11-27"));
        Assert.Throws<FormatException>(() => SinceLastDone.DaysSinceLastDone(R(), null!));
    }

    [Fact]
    public void Invalid_record_key_throws_without_value_in_message()
    {
        var records = R(("2026-11-20", RecordStatus.Done), ("2026-1-5", RecordStatus.Done));
        var ex = Assert.Throws<FormatException>(() => SinceLastDone.DaysSinceLastDone(records, "2026-11-27"));
        Assert.DoesNotContain("2026-1-5", ex.Message);
    }

    [Fact]
    public void Does_not_modify_input()
    {
        var records = R(("2026-11-20", RecordStatus.Done), ("2026-11-28", RecordStatus.Little));
        SinceLastDone.DaysSinceLastDone(records, "2026-11-27");
        Assert.Equal(2, records.Count);
    }
}
