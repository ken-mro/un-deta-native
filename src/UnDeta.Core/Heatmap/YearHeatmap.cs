using UnDeta.Core.Records;
using UnDeta.Core.Time;

namespace UnDeta.Core.Heatmap;

/// <summary>
/// 1年（1月〜12月）ごとのヒートマップ（SPEC「機能」5）。その年の 1月1日〜12月31日を、日曜始まりの週の列（7マス）に並べる。
/// 年の外のマスは null。今日より先の日は未来（<see cref="HeatmapDay.IsFuture"/>、薄く表示する）。
/// 「出た」「ちょっと出た」以外（0、旧値 2、未知の値）は未記録として扱う（reference/pwa/src/lib/heatmap.js と同じ）。
/// 月の見出しは文言を持たず、列の中に月の1日があればその月の番号（1〜12）を持つ（表示は言語別に書式化する）。
/// 表示・読み上げ用に、その年の今日までの「出た」「ちょっと出た」の日数を持つ。
/// </summary>
public sealed class YearHeatmap
{
    private const int DaysPerWeek = 7;

    private YearHeatmap(
        int year,
        IReadOnlyList<IReadOnlyList<HeatmapDay?>> weeks,
        IReadOnlyList<int?> monthLabels,
        int doneCount,
        int littleCount)
    {
        Year = year;
        StartDate = new DateOnly(year, 1, 1);
        EndDate = new DateOnly(year, 12, 31);
        Start = DateKey.ToKey(StartDate);
        End = DateKey.ToKey(EndDate);
        Weeks = weeks;
        MonthLabels = monthLabels;
        DoneCount = doneCount;
        LittleCount = littleCount;
    }

    /// <summary>表示する年。</summary>
    public int Year { get; }

    /// <summary>範囲の最初の日のキー（その年の 1月1日）。</summary>
    public string Start { get; }

    /// <summary>範囲の最後の日のキー（その年の 12月31日）。</summary>
    public string End { get; }

    public DateOnly StartDate { get; }

    public DateOnly EndDate { get; }

    /// <summary>週の列。各列は日曜〜土曜の7マスで、年の外のマスは null。</summary>
    public IReadOnlyList<IReadOnlyList<HeatmapDay?>> Weeks { get; }

    /// <summary>列ごとの月の見出し（その列に月の1日があれば月の番号、なければ null）。<see cref="Weeks"/> と同じ長さ。</summary>
    public IReadOnlyList<int?> MonthLabels { get; }

    /// <summary>その年の今日までの「出た」の日数。</summary>
    public int DoneCount { get; }

    /// <summary>その年の今日までの「ちょっと出た」の日数。</summary>
    public int LittleCount { get; }

    /// <summary>その年の今日までの記録のある日数（「出た」＋「ちょっと出た」）。</summary>
    public int RecordedCount => DoneCount + LittleCount;

    /// <summary>今日の日付キーから組み立てる。不正なキーなら <see cref="FormatException"/>。</summary>
    public static YearHeatmap Build(IReadOnlyDictionary<string, RecordStatus> records, int year, string todayKey)
    {
        ArgumentNullException.ThrowIfNull(records);
        return Build(records, year, DateKey.Parse(todayKey));
    }

    /// <summary>
    /// その年（1〜9999）のヒートマップを組み立てる。範囲外の年は <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static YearHeatmap Build(IReadOnlyDictionary<string, RecordStatus> records, int year, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);

        var start = new DateOnly(year, 1, 1);
        var startNumber = start.DayNumber;
        var endNumber = new DateOnly(year, 12, 31).DayNumber;
        var todayNumber = today.DayNumber;
        // 0001-01-01 の前の日曜は表せないので、日付を作らずに番号だけで並べる（範囲外は null）
        var gridStartNumber = startNumber - (int)start.DayOfWeek; // 日曜 = 0
        var weekCount = ((endNumber - gridStartNumber) / DaysPerWeek) + 1;
        var weeks = new IReadOnlyList<HeatmapDay?>[weekCount];
        var monthLabels = new int?[weekCount];
        var doneCount = 0;
        var littleCount = 0;

        for (var w = 0; w < weekCount; w++)
        {
            var column = new HeatmapDay?[DaysPerWeek];
            for (var d = 0; d < DaysPerWeek; d++)
            {
                var number = gridStartNumber + (w * DaysPerWeek) + d;
                if (number < startNumber || number > endNumber)
                {
                    continue; // 年の外は null（0001-01-01 の前・9999-12-31 の先の日付も作らない）
                }

                var date = DateOnly.FromDayNumber(number);
                var key = DateKey.ToKey(date);
                var status = records.TryGetValue(key, out var s) && RecordStatuses.IsRecorded(s) ? s : RecordStatus.None;
                var isFuture = number > todayNumber;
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

                if (date.Day == 1)
                {
                    monthLabels[w] = date.Month;
                }

                column[d] = new HeatmapDay(key, date, status, number == todayNumber, isFuture);
            }

            weeks[w] = Array.AsReadOnly(column);
        }

        return new YearHeatmap(year, Array.AsReadOnly(weeks), Array.AsReadOnly(monthLabels), doneCount, littleCount);
    }
}
