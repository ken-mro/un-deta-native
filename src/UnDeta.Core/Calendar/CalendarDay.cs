using UnDeta.Core.Records;

namespace UnDeta.Core.Calendar;

/// <summary>カレンダーの1マス（その月の1日分）。</summary>
/// <param name="Date">日付キー（YYYY-MM-DD）。</param>
/// <param name="DateOnly">日付。</param>
/// <param name="Day">日（1〜31）。</param>
/// <param name="Status">状態。「出た」「ちょっと出た」以外は <see cref="RecordStatus.None"/>。</param>
/// <param name="IsToday">今日か。</param>
/// <param name="IsFuture">今日より後か（押せない）。</param>
public sealed record CalendarDay(
    string Date,
    DateOnly DateOnly,
    int Day,
    RecordStatus Status,
    bool IsToday,
    bool IsFuture);
