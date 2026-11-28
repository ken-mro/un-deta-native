using UnDeta.Core.Records;

namespace UnDeta.Core.Heatmap;

/// <summary>ヒートマップの1マス（表示中の年の1日分）。</summary>
/// <param name="Date">日付キー（YYYY-MM-DD）。</param>
/// <param name="DateOnly">日付。</param>
/// <param name="Status">状態。「出た」「ちょっと出た」以外は <see cref="RecordStatus.None"/>。</param>
/// <param name="IsToday">今日か。</param>
/// <param name="IsFuture">今日より先の日か（薄く表示する。数えない）。</param>
public sealed record HeatmapDay(
    string Date,
    DateOnly DateOnly,
    RecordStatus Status,
    bool IsToday,
    bool IsFuture);
