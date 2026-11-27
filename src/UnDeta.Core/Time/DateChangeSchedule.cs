namespace UnDeta.Core.Time;

/// <summary>
/// アプリを開いたまま日付が変わったことに気づくための確認の間隔（SPEC: 日付の境界は端末のローカル時刻）。
/// 次のローカル日付の 0 時を <see cref="Margin"/> だけ過ぎたころに確認する。ただし時計やタイムゾーンの変更にも
/// 追従できるよう、最長でも <see cref="MaxInterval"/> ごとに確認する（確認は日付の比較だけで、DB には触れない）。
/// </summary>
public static class DateChangeSchedule
{
    /// <summary>確認の最長の間隔。</summary>
    public static readonly TimeSpan MaxInterval = TimeSpan.FromMinutes(1);

    /// <summary>0 時を過ぎてから確認するまでの余裕（タイマーが少し早く鳴っても前の日のままにならないように）。</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(1);

    /// <summary>次のローカル日付の 0 時までの時間（常に正）。</summary>
    public static TimeSpan TimeUntilNextDay(DateTimeOffset now)
    {
        var midnight = DateOnly.FromDateTime(now.DateTime).AddDays(1).ToDateTime(TimeOnly.MinValue);
        var remaining = midnight - now.DateTime;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.FromTicks(1);
    }

    /// <summary>0 時までの時間から、次に確認するまでの時間（正、最長 <see cref="MaxInterval"/>）。</summary>
    public static TimeSpan NextCheckDelay(TimeSpan untilNextDay)
    {
        var delay = (untilNextDay > TimeSpan.Zero ? untilNextDay : TimeSpan.Zero) + Margin;
        return delay < MaxInterval ? delay : MaxInterval;
    }

    /// <summary>時計の現在時刻から、次に確認するまでの時間。</summary>
    public static TimeSpan NextCheckDelay(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return NextCheckDelay(TimeUntilNextDay(clock.Now));
    }
}
