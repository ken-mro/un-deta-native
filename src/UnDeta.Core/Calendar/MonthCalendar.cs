using System.Collections.ObjectModel;
using UnDeta.Core.Records;
using UnDeta.Core.Time;

namespace UnDeta.Core.Calendar;

/// <summary>
/// 月のカレンダー。reference/pwa/src/lib/month-calendar.js の buildMonthCalendar と同じ仕様:
/// 日曜始まりの週の行（7マス）に日付を並べ、前後の空きは null。
/// 「出た」「ちょっと出た」以外（0、旧値 2、未知の値）は未記録として扱う。
/// <see cref="DoneCount"/> / <see cref="LittleCount"/> は今日までの日数（未来の記録は数えない）。
/// </summary>
public sealed class MonthCalendar
{
    private const int DaysPerWeek = 7;

    private MonthCalendar(
        int year,
        int month,
        ReadOnlyCollection<IReadOnlyList<CalendarDay?>> weeks,
        int doneCount,
        int littleCount,
        bool canGoPrev,
        bool canGoNext)
    {
        Year = year;
        Month = month;
        MonthKey = Calendar.MonthKey.ToKey(year, month);
        Weeks = weeks;
        DoneCount = doneCount;
        LittleCount = littleCount;
        CanGoPrev = canGoPrev;
        CanGoNext = canGoNext;
    }

    public int Year { get; }

    public int Month { get; }

    /// <summary>月キー（YYYY-MM）。</summary>
    public string MonthKey { get; }

    /// <summary>週の行。各行は日曜〜土曜の7マスで、その月以外のマスは null。</summary>
    public IReadOnlyList<IReadOnlyList<CalendarDay?>> Weeks { get; }

    /// <summary>その月の今日までの「出た」の日数。</summary>
    public int DoneCount { get; }

    /// <summary>その月の今日までの「ちょっと出た」の日数。</summary>
    public int LittleCount { get; }

    /// <summary>前の月へ移動できるか（0001-01 だけ false）。</summary>
    public bool CanGoPrev { get; }

    /// <summary>次の月へ移動できるか（今月より前の月だけ true）。</summary>
    public bool CanGoNext { get; }

    /// <summary>
    /// 月キー・今日の日付キーからカレンダーを組み立てる。どちらかが不正なら <see cref="FormatException"/>。
    /// </summary>
    public static MonthCalendar Build(IReadOnlyDictionary<string, RecordStatus> records, string monthKey, string todayKey)
    {
        ArgumentNullException.ThrowIfNull(records);
        var (year, month) = Calendar.MonthKey.Parse(monthKey);
        return Build(records, year, month, DateKey.Parse(todayKey));
    }

    /// <summary>今日を含む月のカレンダー。</summary>
    public static MonthCalendar ForToday(IReadOnlyDictionary<string, RecordStatus> records, DateOnly today) =>
        Build(records, today.Year, today.Month, today);

    /// <summary>年・月・今日からカレンダーを組み立てる。年・月が範囲外なら <see cref="ArgumentOutOfRangeException"/>。</summary>
    public static MonthCalendar Build(IReadOnlyDictionary<string, RecordStatus> records, int year, int month, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);
        Calendar.MonthKey.EnsureRange(year, month);

        var first = new DateOnly(year, month, 1);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var leading = (int)first.DayOfWeek; // 日曜 = 0
        var cellCount = (leading + daysInMonth + DaysPerWeek - 1) / DaysPerWeek * DaysPerWeek;
        var cells = new CalendarDay?[cellCount];

        var doneCount = 0;
        var littleCount = 0;
        for (var i = 0; i < daysInMonth; i++)
        {
            var date = first.AddDays(i);
            var key = DateKey.ToKey(date);
            var status = records.TryGetValue(key, out var s) && RecordStatuses.IsRecorded(s) ? s : RecordStatus.None;
            var isFuture = date > today;
            if (!isFuture)
            {
                if (status == RecordStatus.Done)
                {
                    doneCount++;
                }
                else if (status == RecordStatus.Little)
                {
                    littleCount++;
                }
            }

            cells[leading + i] = new CalendarDay(key, date, i + 1, status, date == today, isFuture);
        }

        var weeks = new List<IReadOnlyList<CalendarDay?>>(cellCount / DaysPerWeek);
        for (var i = 0; i < cellCount; i += DaysPerWeek)
        {
            weeks.Add(Array.AsReadOnly(cells[i..(i + DaysPerWeek)]));
        }

        var canGoPrev = !(year == 1 && month == 1);
        var canGoNext = (year, month).CompareTo((today.Year, today.Month)) < 0;
        return new MonthCalendar(year, month, weeks.AsReadOnly(), doneCount, littleCount, canGoPrev, canGoNext);
    }
}
