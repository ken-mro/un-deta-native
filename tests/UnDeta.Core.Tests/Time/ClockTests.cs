using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Time;

public class ClockTests
{
    [Fact]
    public void FixedClock_returns_given_time_and_local_date()
    {
        var now = new DateTimeOffset(2026, 11, 27, 23, 59, 30, TimeSpan.FromHours(9));
        IClock clock = new FixedClock(now);

        Assert.Equal(now, clock.Now);
        Assert.Equal(new DateOnly(2026, 11, 27), clock.Today);
    }

    [Fact]
    public void FixedClock_today_uses_the_clock_offset_not_utc()
    {
        // UTC ではまだ前日でも、端末のローカル日付（オフセット込み）で判定する
        var clock = new FixedClock(new DateTimeOffset(2026, 1, 1, 0, 30, 0, TimeSpan.FromHours(9)));

        Assert.Equal(new DateOnly(2026, 1, 1), clock.Today);
    }

    [Fact]
    public void FixedClock_can_advance_across_midnight()
    {
        var clock = new FixedClock(new DateTimeOffset(2024, 2, 28, 23, 59, 0, TimeSpan.FromHours(9)));

        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(new DateOnly(2024, 2, 29), clock.Today);
        Assert.Equal(new TimeOnly(0, 1), TimeOnly.FromTimeSpan(clock.Now.TimeOfDay));
    }

    [Fact]
    public void FixedClock_can_be_set()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        var later = new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

        clock.Set(later);

        Assert.Equal(later, clock.Now);
        Assert.Equal(new DateOnly(2027, 1, 1), clock.Today);
    }

    [Fact]
    public void FixedClock_from_local_date_starts_at_noon()
    {
        var clock = FixedClock.At(new DateOnly(2026, 3, 31));

        Assert.Equal(new DateOnly(2026, 3, 31), clock.Today);
        Assert.Equal(12, clock.Now.Hour);
    }

    [Fact]
    public void SystemClock_reports_local_now_and_today()
    {
        IClock clock = new SystemClock();

        var before = DateTimeOffset.Now;
        var now = clock.Now;
        var after = DateTimeOffset.Now;

        Assert.InRange(now, before, after);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(now), now.Offset);
        // 日付の境界をまたいだ瞬間でも矛盾しないよう、Today は前後どちらかのローカル日付
        var today = clock.Today;
        Assert.Contains(today, new[] { DateOnly.FromDateTime(before.DateTime), DateOnly.FromDateTime(DateTimeOffset.Now.DateTime) });
    }

    [Fact]
    public void SystemClock_uses_the_given_time_provider()
    {
        var provider = new StubTimeProvider(
            new DateTimeOffset(2026, 12, 31, 15, 30, 0, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("Test+9", TimeSpan.FromHours(9), "Test+9", "Test+9"));
        IClock clock = new SystemClock(provider);

        Assert.Equal(TimeSpan.FromHours(9), clock.Now.Offset);
        Assert.Equal(new DateOnly(2027, 1, 1), clock.Today);
    }

    private sealed class StubTimeProvider(DateTimeOffset utcNow, TimeZoneInfo zone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
        public override TimeZoneInfo LocalTimeZone => zone;
    }
}
