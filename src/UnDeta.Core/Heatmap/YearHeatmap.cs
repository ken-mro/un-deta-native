using UnDeta.Core.Records;
using UnDeta.Core.Time;

namespace UnDeta.Core.Heatmap;

/// <summary>
/// 直近1年のヒートマップ。reference/pwa/src/lib/heatmap.js の buildHeatmap と同じ仕様:
/// 今日を含む直近 <see cref="DayCount"/> 日を、日曜始まりの週の列（7マス）に並べる。範囲外のマスは null。
/// 「出た」「ちょっと出た」以外（0、旧値 2、未知の値）は未記録として扱う。
/// 月の見出しは文言を持たず、列の中に月の1日があればその月の番号（1〜12）を持つ（表示は言語別に書式化する）。
/// 読み上げ用に、範囲内の「出た」「ちょっと出た」の日数を持つ。
/// </summary>
public sealed class YearHeatmap
{
    /// <summary>表示する日数（今日を含む）。</summary>
    public const int DayCount = 365;

    private const int DaysPerWeek = 7;

    private YearHeatmap(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyList<IReadOnlyList<HeatmapDay?>> weeks,
        IReadOnlyList<int?> monthLabels,
        int doneCount,
        int littleCount)
    {
        StartDate = startDate;
        EndDate = endDate;
        Start = DateKey.ToKey(startDate);
        End = DateKey.ToKey(endDate);
        Weeks = weeks;
        MonthLabels = monthLabels;
        DoneCount = doneCount;
        LittleCount = littleCount;
    }

    /// <summary>範囲の最初の日のキー（今日の 364 日前）。</summary>
    public string Start { get; }

    /// <summary>範囲の最後の日のキー（今日）。</summary>
    public string End { get; }

    public DateOnly StartDate { get; }

    public DateOnly EndDate { get; }

    /// <summary>週の列。各列は日曜〜土曜の7マスで、範囲外のマスは null。</summary>
    public IReadOnlyList<IReadOnlyList<HeatmapDay?>> Weeks { get; }

    /// <summary>列ごとの月の見出し（その列に範囲内の月の1日があれば月の番号、なければ null）。<see cref="Weeks"/> と同じ長さ。</summary>
    public IReadOnlyList<int?> MonthLabels { get; }

    /// <summary>範囲内の「出た」の日数。</summary>
    public int DoneCount { get; }

    /// <summary>範囲内の「ちょっと出た」の日数。</summary>
    public int LittleCount { get; }

    /// <summary>範囲内の記録のある日数（「出た」＋「ちょっと出た」）。</summary>
    public int RecordedCount => DoneCount + LittleCount;

    /// <summary>今日の日付キーから組み立てる。不正なキーなら <see cref="FormatException"/>。</summary>
    public static YearHeatmap Build(IReadOnlyDictionary<string, RecordStatus> records, string todayKey)
    {
        ArgumentNullException.ThrowIfNull(records);
        return Build(records, DateKey.Parse(todayKey));
    }

    /// <summary>
    /// 今日の日付から組み立てる。グリッドの最初の日が <see cref="DateOnly.MinValue"/> より前になる場合は
    /// <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static YearHeatmap Build(IReadOnlyDictionary<string, RecordStatus> records, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);

        var endNumber = today.DayNumber;
        var startNumber = endNumber - (DayCount - 1);
        if (startNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(today), "日付の範囲を超えています。");
        }

        var start = DateOnly.FromDayNumber(startNumber);
        var gridStartNumber = startNumber - (int)start.DayOfWeek; // 日曜 = 0
        if (gridStartNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(today), "日付の範囲を超えています。");
        }

        // JS 版のループと同じく、今日を含む列まで（列の土曜が今日以降になった列で止める）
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
                    continue; // 範囲外は null（9999-12-31 の先の日付も作らない）
                }

                var date = DateOnly.FromDayNumber(number);
                var key = DateKey.ToKey(date);
                var status = records.TryGetValue(key, out var s) && RecordStatuses.IsRecorded(s) ? s : RecordStatus.None;
                if (status == RecordStatus.Done)
                {
                    doneCount++;
                }
                else if (status == RecordStatus.Little)
                {
                    littleCount++;
                }

                if (date.Day == 1)
                {
                    monthLabels[w] = date.Month;
                }

                column[d] = new HeatmapDay(key, date, status, number == endNumber);
            }

            weeks[w] = Array.AsReadOnly(column);
        }

        return new YearHeatmap(start, today, Array.AsReadOnly(weeks), Array.AsReadOnly(monthLabels), doneCount, littleCount);
    }
}
