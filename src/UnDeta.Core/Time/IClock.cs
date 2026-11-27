namespace UnDeta.Core.Time;

/// <summary>
/// 時計の抽象。日付の境界は端末のローカル時刻で判定する（SPEC）。
/// ViewModel やロジックはこれを注入して使い、テストでは <see cref="FixedClock"/> に差し替える。
/// </summary>
public interface IClock
{
    /// <summary>現在時刻（ローカルのオフセット付き）。</summary>
    DateTimeOffset Now { get; }

    /// <summary>今日のローカル日付。</summary>
    DateOnly Today { get; }
}
