using UnDeta.Core.Records;

namespace UnDeta.Core.Heatmap;

/// <summary>ヒートマップの1マス（直近1年の範囲内の1日分）。</summary>
/// <param name="Date">日付キー（YYYY-MM-DD）。</param>
/// <param name="DateOnly">日付。</param>
/// <param name="Status">状態。「出た」「ちょっと出た」以外は <see cref="RecordStatus.None"/>。</param>
/// <param name="IsToday">今日か（範囲の最後の日）。</param>
public sealed record HeatmapDay(
    string Date,
    DateOnly DateOnly,
    RecordStatus Status,
    bool IsToday);
