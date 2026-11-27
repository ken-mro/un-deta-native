using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Time;

/// <summary>
/// reference/pwa/src/lib/date.js と同じ振る舞いを固定する。
/// </summary>
public class DateKeyTests
{
    [Theory]
    [InlineData(2026, 11, 27, "2026-11-27")]
    [InlineData(2026, 1, 5, "2026-01-05")]
    [InlineData(999, 3, 9, "0999-03-09")]
    [InlineData(1, 1, 1, "0001-01-01")]
    [InlineData(9999, 12, 31, "9999-12-31")]
    public void ToKey_formats_zero_padded(int y, int m, int d, string expected)
    {
        Assert.Equal(expected, DateKey.ToKey(new DateOnly(y, m, d)));
    }

    [Theory]
    [InlineData("2026-11-27")]
    [InlineData("2024-02-29")]
    [InlineData("2000-02-29")]
    [InlineData("0001-01-01")]
    [InlineData("9999-12-31")]
    public void IsValid_accepts_real_dates(string key)
    {
        Assert.True(DateKey.IsValid(key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-1-05")]
    [InlineData("2026/11/27")]
    [InlineData("20261127")]
    [InlineData(" 2026-11-27")]
    [InlineData("2026-11-27 ")]
    [InlineData("2026-11-27\n")]
    [InlineData("2026-11-27T00:00")]
    [InlineData("2026-13-01")]
    [InlineData("2026-00-10")]
    [InlineData("2026-11-00")]
    [InlineData("2026-11-31")]
    [InlineData("2023-02-29")]
    [InlineData("1900-02-29")]
    [InlineData("0000-01-01")]
    [InlineData("+2026-11-27")]
    [InlineData("２０２６-１１-２７")] // 全角数字
    [InlineData("٢٠٢٦-١١-٢٧")] // アラビア・インド数字（\d に一致してしまう文字）
    public void IsValid_rejects_malformed_or_nonexistent(string? key)
    {
        Assert.False(DateKey.IsValid(key));
        Assert.False(DateKey.TryParse(key, out _));
    }

    [Fact]
    public void Parse_returns_date()
    {
        Assert.Equal(new DateOnly(2024, 2, 29), DateKey.Parse("2024-02-29"));
        Assert.True(DateKey.TryParse("0999-03-09", out var d));
        Assert.Equal(new DateOnly(999, 3, 9), d);
    }

    [Theory]
    [InlineData("2023-02-29")]
    [InlineData("bad")]
    public void Parse_throws_on_invalid(string key)
    {
        Assert.Throws<FormatException>(() => DateKey.Parse(key));
    }

    [Fact]
    public void Parse_throws_on_null()
    {
        Assert.Throws<FormatException>(() => DateKey.Parse(null!));
    }

    [Fact]
    public void Parse_error_message_does_not_contain_the_value()
    {
        // 記録データ（日付）を例外メッセージに出さない
        var ex = Assert.Throws<FormatException>(() => DateKey.Parse("2023-02-29"));
        Assert.DoesNotContain("2023", ex.Message);
    }

    [Theory]
    [InlineData("2026-11-27", 1, "2026-11-28")]
    [InlineData("2026-11-27", 0, "2026-11-27")]
    [InlineData("2026-11-27", -1, "2026-11-26")]
    [InlineData("2026-01-31", 1, "2026-02-01")] // 月末
    [InlineData("2026-03-01", -1, "2026-02-28")] // 平年の2月末
    [InlineData("2024-02-28", 1, "2024-02-29")] // うるう日
    [InlineData("2024-02-29", 1, "2024-03-01")]
    [InlineData("2024-03-01", -1, "2024-02-29")]
    [InlineData("2000-02-28", 1, "2000-02-29")] // 400年ごとのうるう年
    [InlineData("1900-02-28", 1, "1900-03-01")] // 100年ごとは平年
    [InlineData("2026-12-31", 1, "2027-01-01")] // 年跨ぎ
    [InlineData("2027-01-01", -1, "2026-12-31")]
    [InlineData("2026-11-27", 365, "2027-11-27")]
    [InlineData("2024-01-01", 366, "2025-01-01")]
    [InlineData("2026-11-27", -364, "2025-11-28")]
    public void AddDays_handles_month_end_leap_and_year(string key, int n, string expected)
    {
        Assert.Equal(expected, DateKey.AddDays(key, n));
    }

    [Fact]
    public void AddDays_throws_on_invalid_key()
    {
        Assert.Throws<FormatException>(() => DateKey.AddDays("2026-02-30", 1));
    }

    [Fact]
    public void AddDays_throws_when_out_of_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DateKey.AddDays("9999-12-31", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DateKey.AddDays("0001-01-01", -1));
    }

    [Theory]
    [InlineData("2026-11-27", "2026-11-27", 0)]
    [InlineData("2026-11-26", "2026-11-27", 1)]
    [InlineData("2026-11-27", "2026-11-26", -1)]
    [InlineData("2024-02-28", "2024-03-01", 2)] // うるう年
    [InlineData("2023-02-28", "2023-03-01", 1)] // 平年
    [InlineData("2026-12-31", "2027-01-01", 1)] // 年跨ぎ
    [InlineData("2024-01-01", "2025-01-01", 366)]
    [InlineData("2025-01-01", "2026-01-01", 365)]
    [InlineData("2026-03-28", "2026-03-30", 2)] // 欧州の夏時間切り替えを含む期間
    public void DiffDays_returns_b_minus_a(string a, string b, int expected)
    {
        Assert.Equal(expected, DateKey.DiffDays(a, b));
    }

    [Fact]
    public void DiffDays_throws_on_invalid_key()
    {
        Assert.Throws<FormatException>(() => DateKey.DiffDays("2026-11-27", "x"));
        Assert.Throws<FormatException>(() => DateKey.DiffDays("2026-11-31", "2026-11-27"));
    }

    [Fact]
    public void AddDays_and_DiffDays_round_trip()
    {
        var start = "2023-12-30";
        for (var n = -800; n <= 800; n += 37)
        {
            Assert.Equal(n, DateKey.DiffDays(start, DateKey.AddDays(start, n)));
        }
    }
}
