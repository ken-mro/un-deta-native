namespace UnDeta.Core.Time;

/// <summary>端末の時計とタイムゾーンを使う実装。</summary>
public sealed class SystemClock : IClock
{
    private readonly TimeProvider _provider;

    public SystemClock() : this(TimeProvider.System) { }

    public SystemClock(TimeProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
    }

    public DateTimeOffset Now => _provider.GetLocalNow();

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);
}
