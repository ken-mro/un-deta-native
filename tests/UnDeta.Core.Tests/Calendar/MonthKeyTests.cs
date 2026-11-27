using UnDeta.Core.Calendar;

namespace UnDeta.Core.Tests.Calendar;

/// <summary>月キー（YYYY-MM）。reference/pwa/src/lib/month-calendar.js の isValidMonthKey / monthOf / addMonths と同じ振る舞い。</summary>
public class MonthKeyTests
{
    [Theory]
    [InlineData("2026-11")]
    [InlineData("2026-01")]
    [InlineData("2026-12")]
    [InlineData("0001-01")]
    [InlineData("9999-12")]
    public void Valid_keys(string key) => Assert.True(MonthKey.IsValid(key));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-00")]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("26-11")]
    [InlineData("2026/11")]
    [InlineData("2026-11-01")]
    [InlineData("2026-11\n")]
    [InlineData(" 2026-11")]
    [InlineData("２０２６-11")]
    [InlineData("2026-１1")]
    [InlineData("0000-01")]
    [InlineData("abcd-ef")]
    public void Invalid_keys(string? key) => Assert.False(MonthKey.IsValid(key));

    [Fact]
    public void TryParse_returns_year_and_month()
    {
        Assert.True(MonthKey.TryParse("2026-03", out var year, out var month));
        Assert.Equal(2026, year);
        Assert.Equal(3, month);
    }

    [Theory]
    [InlineData(2026, 11, "2026-11")]
    [InlineData(2026, 1, "2026-01")]
    [InlineData(1, 1, "0001-01")]
    public void ToKey_pads(int year, int month, string expected) => Assert.Equal(expected, MonthKey.ToKey(year, month));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10000, 1)]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    public void ToKey_out_of_range_throws(int year, int month) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonthKey.ToKey(year, month));

    [Theory]
    [InlineData("2026-11-27", "2026-11")]
    [InlineData("2024-02-29", "2024-02")]
    [InlineData("2027-01-01", "2027-01")]
    public void Of_date_key(string dateKey, string expected) => Assert.Equal(expected, MonthKey.Of(dateKey));

    [Fact]
    public void Of_date_only() => Assert.Equal("2026-11", MonthKey.Of(new DateOnly(2026, 11, 27)));

    [Theory]
    [InlineData("2026-11")]
    [InlineData("2026-02-30")]
    [InlineData("")]
    public void Of_invalid_date_key_throws(string dateKey) =>
        Assert.Throws<FormatException>(() => MonthKey.Of(dateKey));

    [Theory]
    [InlineData("2026-11", 1, "2026-12")]
    [InlineData("2026-12", 1, "2027-01")]
    [InlineData("2027-01", -1, "2026-12")]
    [InlineData("2026-11", 0, "2026-11")]
    [InlineData("2026-11", 14, "2028-01")]
    [InlineData("2026-11", -11, "2025-12")]
    [InlineData("2026-11", -23, "2024-12")]
    [InlineData("2026-11", -24, "2024-11")]
    [InlineData("0001-02", -1, "0001-01")]
    [InlineData("9999-11", 1, "9999-12")]
    public void AddMonths(string key, int n, string expected) => Assert.Equal(expected, MonthKey.AddMonths(key, n));

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("")]
    public void AddMonths_invalid_key_throws(string key) =>
        Assert.Throws<FormatException>(() => MonthKey.AddMonths(key, 1));

    [Theory]
    [InlineData("0001-01", -1)]
    [InlineData("9999-12", 1)]
    [InlineData("2026-11", int.MaxValue)]
    [InlineData("2026-11", int.MinValue)]
    public void AddMonths_out_of_range_throws(string key, int n) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonthKey.AddMonths(key, n));

    [Fact]
    public void Exception_messages_do_not_contain_the_value()
    {
        var ex = Assert.Throws<FormatException>(() => MonthKey.AddMonths("2026-13", 1));
        Assert.DoesNotContain("2026-13", ex.Message);
        var ex2 = Assert.Throws<FormatException>(() => MonthKey.Of("2026-02-30"));
        Assert.DoesNotContain("2026-02-30", ex2.Message);
    }

    [Theory]
    [InlineData("2026-11", 2026, 11, 1)]
    [InlineData("2024-02", 2024, 2, 1)]
    public void FirstDay(string key, int y, int m, int d) => Assert.Equal(new DateOnly(y, m, d), MonthKey.FirstDay(key));
}
