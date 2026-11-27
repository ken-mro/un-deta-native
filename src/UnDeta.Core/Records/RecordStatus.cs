namespace UnDeta.Core.Records;

/// <summary>
/// 1日の記録の状態。番号は PWA 版のバックアップ値と同じ。
/// 2（旧「出てない」）は存在しない値で、読み込み時は未記録として捨てる（<see cref="RecordStatuses.TryNormalize"/>）。
/// </summary>
public enum RecordStatus
{
    /// <summary>未記録（DB には行を持たない）</summary>
    None = 0,

    /// <summary>出た</summary>
    Done = 1,

    /// <summary>ちょっと出た</summary>
    Little = 3,
}
