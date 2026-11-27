using UnDeta.Core.Time;

namespace UnDeta.Core.Records;

/// <summary>
/// 「前回の『出た』から N日」。reference/pwa/src/lib/since.js の daysSinceLastDone と同じ仕様。
/// 例外メッセージには日付（記録データ）を含めない。
/// </summary>
public static class SinceLastDone
{
    /// <summary>
    /// 基準日以前で最後の「出た」（「ちょっと出た」を含む）からの日数。一度もなければ null。
    /// 基準日より後の記録・未記録（0、旧値 2、未知の値）は無視する。
    /// 基準日のキー、または記録として扱う日のキーが不正なら <see cref="FormatException"/>。
    /// </summary>
    public static int? DaysSinceLastDone(IReadOnlyDictionary<string, RecordStatus> records, string todayKey)
    {
        if (!DateKey.TryParse(todayKey, out var today))
        {
            throw new FormatException("不正な日付キーです。");
        }
        return DaysSinceLastDone(records, today);
    }

    /// <inheritdoc cref="DaysSinceLastDone(IReadOnlyDictionary{string, RecordStatus}, string)"/>
    public static int? DaysSinceLastDone(IReadOnlyDictionary<string, RecordStatus> records, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);

        DateOnly? last = null;
        foreach (var (key, status) in records)
        {
            if (!RecordStatuses.IsRecorded(status))
            {
                continue;
            }
            if (!DateKey.TryParse(key, out var date))
            {
                throw new FormatException("不正な日付キーが含まれています。");
            }
            if (date <= today && (last is null || date > last))
            {
                last = date;
            }
        }
        return last is { } d ? today.DayNumber - d.DayNumber : null;
    }

    /// <summary>
    /// ホームに表示する日数。今日記録していれば（0日）、または記録が1件もなければ null（表示しない）。
    /// </summary>
    public static int? ForDisplay(IReadOnlyDictionary<string, RecordStatus> records, string todayKey) =>
        HideZero(DaysSinceLastDone(records, todayKey));

    /// <inheritdoc cref="ForDisplay(IReadOnlyDictionary{string, RecordStatus}, string)"/>
    public static int? ForDisplay(IReadOnlyDictionary<string, RecordStatus> records, DateOnly today) =>
        HideZero(DaysSinceLastDone(records, today));

    private static int? HideZero(int? days) => days is 0 ? null : days;
}
