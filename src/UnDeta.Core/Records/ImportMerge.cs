using System.Collections.ObjectModel;
using UnDeta.Core.Time;

namespace UnDeta.Core.Records;

/// <summary>統合で、同じ日に今の記録と読み込む記録が異なるときにどちらを残すか。</summary>
public enum ConflictResolution
{
    /// <summary>読み込む側を優先する。</summary>
    PreferIncoming,

    /// <summary>今の記録を優先する。</summary>
    PreferCurrent,
}

/// <summary>衝突: 同じ日に両方とも記録があり、値が異なる。</summary>
public sealed record RecordConflict(string Date, RecordStatus Current, RecordStatus Incoming);

/// <summary>読み込み前の確認用の集計（import-merge.js の analyzeImport と同じ）。</summary>
/// <param name="Added">読み込む側にだけある日数。</param>
/// <param name="Same">両方にあって同じ値の日数。</param>
/// <param name="Conflicts">両方にあって値が異なる日（日付順）。</param>
/// <param name="OnlyCurrent">今の記録にだけある日数。</param>
public sealed record ImportAnalysis(int Added, int Same, IReadOnlyList<RecordConflict> Conflicts, int OnlyCurrent)
{
    public bool HasConflicts => Conflicts.Count > 0;

    public bool Equals(ImportAnalysis? other) =>
        other is not null
        && Added == other.Added
        && Same == other.Same
        && OnlyCurrent == other.OnlyCurrent
        && Conflicts.SequenceEqual(other.Conflicts);

    public override int GetHashCode() => HashCode.Combine(Added, Same, Conflicts.Count, OnlyCurrent);
}

/// <summary>
/// 読み込みの「上書き」「統合」（純粋関数）。reference/pwa/src/lib/import-merge.js と同じ仕様。
/// 入力は正規化済み（日付キーが正しく、状態は「出た」「ちょっと出た」だけ）であること。満たさなければ
/// <see cref="ArgumentException"/>（メッセージに値を含めない）。戻り値は日付順の読み取り専用辞書。
/// </summary>
public static class ImportMerge
{
    /// <summary>取り込み前の確認用の集計。</summary>
    public static ImportAnalysis Analyze(
        IReadOnlyDictionary<string, RecordStatus> current,
        IReadOnlyDictionary<string, RecordStatus> incoming)
    {
        Validate(current, nameof(current));
        Validate(incoming, nameof(incoming));

        var conflicts = new List<RecordConflict>();
        int added = 0, same = 0;
        foreach (var (date, value) in incoming.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (!current.TryGetValue(date, out var existing))
            {
                added++;
            }
            else if (existing == value)
            {
                same++;
            }
            else
            {
                conflicts.Add(new RecordConflict(date, existing, value));
            }
        }
        var onlyCurrent = current.Keys.Count(d => !incoming.ContainsKey(d));
        return new ImportAnalysis(added, same, new ReadOnlyCollection<RecordConflict>(conflicts), onlyCurrent);
    }

    /// <summary>上書き: 読み込んだ内容で置き換える。</summary>
    public static IReadOnlyDictionary<string, RecordStatus> Overwrite(
        IReadOnlyDictionary<string, RecordStatus> current,
        IReadOnlyDictionary<string, RecordStatus> incoming)
    {
        Validate(current, nameof(current));
        Validate(incoming, nameof(incoming));
        return Freeze(new SortedDictionary<string, RecordStatus>(incoming.ToDictionary(StringComparer.Ordinal), StringComparer.Ordinal));
    }

    /// <summary>統合: 両方の記録を合わせる。未記録は相手の記録を消さない。衝突日は <paramref name="resolution"/> に従う。</summary>
    public static IReadOnlyDictionary<string, RecordStatus> Merge(
        IReadOnlyDictionary<string, RecordStatus> current,
        IReadOnlyDictionary<string, RecordStatus> incoming,
        ConflictResolution resolution)
    {
        Validate(current, nameof(current));
        Validate(incoming, nameof(incoming));
        var (first, second) = resolution switch
        {
            ConflictResolution.PreferIncoming => (current, incoming),
            ConflictResolution.PreferCurrent => (incoming, current),
            _ => throw new ArgumentOutOfRangeException(nameof(resolution), "衝突時の扱いが不正です。"),
        };

        var result = new SortedDictionary<string, RecordStatus>(StringComparer.Ordinal);
        foreach (var (date, value) in first)
        {
            result[date] = value;
        }
        foreach (var (date, value) in second)
        {
            result[date] = value;
        }
        return Freeze(result);
    }

    private static IReadOnlyDictionary<string, RecordStatus> Freeze(SortedDictionary<string, RecordStatus> records) =>
        new ReadOnlyDictionary<string, RecordStatus>(records);

    /// <summary>読み込む記録が正規化済み（正しい日付キー、状態は「出た」「ちょっと出た」のみ）か。違えば <see cref="ArgumentException"/>。</summary>
    internal static void Validate(IReadOnlyDictionary<string, RecordStatus> records, string paramName)
    {
        ArgumentNullException.ThrowIfNull(records, paramName);
        foreach (var (date, status) in records)
        {
            if (!DateKey.IsValid(date))
            {
                throw new ArgumentException("不正な日付キーが含まれています。", paramName);
            }
            if (!RecordStatuses.IsRecorded(status))
            {
                throw new ArgumentException("「出た」「ちょっと出た」以外の状態が含まれています。", paramName);
            }
        }
    }
}
