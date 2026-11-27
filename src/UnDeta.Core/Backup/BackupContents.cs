using UnDeta.Core.Records;

namespace UnDeta.Core.Backup;

/// <summary>
/// 検証に通ったバックアップの中身。<see cref="Records"/> は「出た」「ちょっと出た」だけ（旧値 2 は捨てた後）の日付順・読み取り専用。
/// 確認画面には <see cref="Count"/>・<see cref="FirstDate"/>・<see cref="LastDate"/> を見せ、適用は
/// <c>RecordRepository.ApplyOverwrite</c> / <c>ApplyMerge</c> に <see cref="Records"/> を渡す。
/// </summary>
public sealed record BackupContents(
    BackupManifest Manifest,
    IReadOnlyDictionary<string, RecordStatus> Records,
    DateOnly? FirstDate,
    DateOnly? LastDate)
{
    /// <summary>読み込む記録の件数（旧値 2 を捨てた後）。</summary>
    public int Count => Records.Count;
}
