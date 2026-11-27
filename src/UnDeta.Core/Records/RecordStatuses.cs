using UnDeta.Core.Time;

namespace UnDeta.Core.Records;

/// <summary>
/// 状態値の判定・変換・正規化。reference/pwa/src/lib/records.js と同じ扱い。
/// 例外メッセージには日付・状態（記録データ）を含めない。
/// </summary>
public static class RecordStatuses
{
    /// <summary>旧仕様の「出てない」。読み込み時は未記録として捨てる。</summary>
    internal const long LegacyNotYet = 2;

    /// <summary>記録として扱う値（「出た」「ちょっと出た」）か。</summary>
    public static bool IsRecorded(RecordStatus status) =>
        status is RecordStatus.Done or RecordStatus.Little;

    /// <summary>列挙の定義済みの値（0 / 1 / 3）か。</summary>
    public static bool IsDefined(RecordStatus status) =>
        status is RecordStatus.None || IsRecorded(status);

    /// <summary>DB の <c>records.status</c> に保存できる値（1 / 3）か。</summary>
    public static bool IsValidStoredValue(long raw) =>
        raw == (long)RecordStatus.Done || raw == (long)RecordStatus.Little;

    /// <summary>
    /// 外部（バックアップ等）から読んだ値を正規化する。0〜3 を受け付け、旧値 2 は <see cref="RecordStatus.None"/> にする。
    /// それ以外の値は false（呼び出し側で拒否する）。
    /// </summary>
    public static bool TryNormalize(long raw, out RecordStatus status)
    {
        switch (raw)
        {
            case (long)RecordStatus.Done:
                status = RecordStatus.Done;
                return true;
            case (long)RecordStatus.Little:
                status = RecordStatus.Little;
                return true;
            case (long)RecordStatus.None:
            case LegacyNotYet:
                status = RecordStatus.None;
                return true;
            default:
                status = RecordStatus.None;
                return false;
        }
    }

    /// <summary>DB に保存する値。「出た」「ちょっと出た」以外は例外。</summary>
    public static int ToStoredValue(RecordStatus status) =>
        IsRecorded(status)
            ? (int)status
            : throw new ArgumentOutOfRangeException(nameof(status), "保存できない状態値です。");

    /// <summary>DB から読んだ値を状態にする。1 / 3 以外は例外。</summary>
    public static RecordStatus FromStoredValue(long raw) =>
        IsValidStoredValue(raw)
            ? (RecordStatus)raw
            : throw new ArgumentOutOfRangeException(nameof(raw), "不正な状態値です。");

    /// <summary>
    /// 日付キー → 生の状態値 の集まりを検証・正規化する。「出た」「ちょっと出た」だけを残し、0 と旧値 2 は捨てる。
    /// 日付キーが不正、または状態値が 0〜3 以外なら <see cref="FormatException"/>。
    /// </summary>
    public static IReadOnlyDictionary<string, RecordStatus> Normalize(IEnumerable<KeyValuePair<string, long>> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        var result = new Dictionary<string, RecordStatus>(StringComparer.Ordinal);
        foreach (var (key, raw) in records)
        {
            if (!DateKey.IsValid(key))
            {
                throw new FormatException("不正な日付キーが含まれています。");
            }
            if (!TryNormalize(raw, out var status))
            {
                throw new FormatException("不正な状態値が含まれています。");
            }
            if (IsRecorded(status))
            {
                result[key] = status;
            }
        }
        return result.AsReadOnly();
    }
}
