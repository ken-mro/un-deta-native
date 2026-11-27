using System.Globalization;

namespace UnDeta.Core.Calendar;

/// <summary>
/// カレンダーの曜日の見出しが列に収まるかの判断。文字サイズを大きくして「Mon」が「Mo / n」のように
/// 途中で折り返すときは、全部の曜日を頭の1文字（「M」）にそろえる。測り方は App（実際の文字）から渡す。
/// </summary>
public static class WeekdayHeaderFit
{
    /// <summary>
    /// 見出しを選ぶ。どれか1つでも列の幅を超えるなら、全部を頭の1文字（書記素1つ）にする。
    /// 幅がまだ分からない（0 以下・NaN）ときはそのまま。
    /// </summary>
    /// <param name="headers">曜日の見出し（日曜始まり）。</param>
    /// <param name="columnWidth">1列の幅。</param>
    /// <param name="measureWidth">文字を1行で描いたときの幅を返す。</param>
    public static IReadOnlyList<string> Choose(IReadOnlyList<string> headers, double columnWidth, Func<string, double> measureWidth)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(measureWidth);

        var fits = double.IsNaN(columnWidth) || columnWidth <= 0 || headers.All(h => measureWidth(h) <= columnWidth);
        var chosen = fits ? headers.ToArray() : headers.Select(FirstCharacter).ToArray();
        return Array.AsReadOnly(chosen);
    }

    /// <summary>グリッドの幅と列のすき間から1列の幅を出す（分からなければ 0）。</summary>
    public static double ColumnWidth(double gridWidth, double columnSpacing, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        if (double.IsNaN(gridWidth))
        {
            return 0;
        }

        return Math.Max(0, (gridWidth - (columnSpacing * (columns - 1))) / columns);
    }

    private static string FirstCharacter(string s) =>
        string.IsNullOrEmpty(s) ? s : StringInfo.GetNextTextElement(s, 0);
}
