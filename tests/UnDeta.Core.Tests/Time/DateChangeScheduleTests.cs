using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Time;

/// <summary>
/// 開いたまま日付が変わったときの確認の間隔（SPEC: アプリを開いたまま日付が変わったときにも表示を更新する）:
/// 次の 0 時を少し過ぎたころに確認し、時計やタイムゾーンの変更にも追従できるよう、最長でも一定の間隔で確認する。
/// </summary>
public sealed class DateChangeScheduleTests
{
    [Fact]
    public void Constants_AreSensible()
    {
        Assert.Equal(TimeSpan.FromMinutes(1), DateChangeSchedule.MaxInterval);
        Assert.Equal(TimeSpan.FromSeconds(1), DateChangeSchedule.Margin);
    }

    [Fact]
    public void NextCheckDelay_FarFromMidnight_IsMaxInterval()
    {
        Assert.Equal(DateChangeSchedule.MaxInterval, DateChangeSchedule.NextCheckDelay(TimeSpan.FromHours(5)));
    }

    [Fact]
    public void NextCheckDelay_NearMidnight_IsJustAfterMidnight()
    {
        Assert.Equal(TimeSpan.FromSeconds(31), DateChangeSchedule.NextCheckDelay(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void NextCheckDelay_ExactlyAtBoundary_IsMaxInterval()
    {
        // 0 時まで 59 秒 → 60 秒後（ちょうど最長の間隔）
        Assert.Equal(TimeSpan.FromMinutes(1), DateChangeSchedule.NextCheckDelay(TimeSpan.FromSeconds(59)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void NextCheckDelay_NonPositive_IsStillPositive(long ticks)
    {
        var delay = DateChangeSchedule.NextCheckDelay(TimeSpan.FromTicks(ticks));
        Assert.True(delay > TimeSpan.Zero);
        Assert.True(delay <= DateChangeSchedule.MaxInterval);
    }

    [Fact]
    public void NextCheckDelay_FromClock_UsesLocalMidnight()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 11, 27, 23, 59, 50, TimeSpan.FromHours(9)));
        Assert.Equal(TimeSpan.FromSeconds(11), DateChangeSchedule.NextCheckDelay(clock));

        clock.Set(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.FromHours(9)));
        Assert.Equal(DateChangeSchedule.MaxInterval, DateChangeSchedule.NextCheckDelay(clock));
    }

    [Theory]
    [InlineData(23, 59, 59, 1)]
    [InlineData(0, 0, 0, 86400)]
    [InlineData(12, 0, 0, 43200)]
    public void TimeUntilNextDay_IsUntilLocalMidnight(int h, int m, int s, int expectedSeconds)
    {
        var now = new DateTimeOffset(2026, 11, 27, h, m, s, TimeSpan.FromHours(-5));
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), DateChangeSchedule.TimeUntilNextDay(now));
    }

    [Fact]
    public void NextCheckDelay_RejectsNullClock()
    {
        Assert.Throws<ArgumentNullException>(() => DateChangeSchedule.NextCheckDelay((IClock)null!));
    }
}
