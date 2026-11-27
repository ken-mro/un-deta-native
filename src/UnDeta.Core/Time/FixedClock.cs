namespace UnDeta.Core.Time;

/// <summary>テスト用の固定時計。<see cref="Set"/> / <see cref="Advance"/> で日付の変化を再現できる。</summary>
public sealed class FixedClock : IClock
{
    public FixedClock(DateTimeOffset now) => Now = now;

    /// <summary>指定したローカル日付の正午（オフセット 0）で作る。</summary>
    public static FixedClock At(DateOnly date) =>
        new(new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));

    public DateTimeOffset Now { get; private set; }

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    public void Set(DateTimeOffset now) => Now = now;

    public void Advance(TimeSpan by) => Now = Now.Add(by);
}
