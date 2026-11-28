using UnDeta.Core.Records;

namespace UnDeta.Core.Theme;

/// <summary>
/// ヒートマップのマスの見た目と並べ方（reference/pwa/styles.css の .heatmap-* / .legend-swatch と同じ）。
/// 左に曜日の列、上に月の見出しの行を置き、その右下に週の列（日曜始まりの7マス）を並べる。
/// 座標は描画領域の左上を原点とする（単位は MAUI の論理ピクセル）。App はこの値どおりに描くだけ。
/// </summary>
public static class HeatmapCellAppearance
{
    /// <summary>マスの一辺（PWA 版の --cell: 14px）。</summary>
    public const double CellSize = 14;

    /// <summary>マスどうしのすき間（PWA 版の --cell-gap: 3px）。</summary>
    public const double Gap = 3;

    /// <summary>マスの角丸（PWA 版の border-radius: 3px）。</summary>
    public const double CornerRadius = 3;

    /// <summary>今日の外枠の太さ（PWA 版の outline: 2px）。</summary>
    public const double OutlineWidth = 2;

    /// <summary>今日の外枠とマスの間（PWA 版の outline-offset: 1px）。</summary>
    public const double OutlineOffset = 1;

    /// <summary>描画領域の内側の余白（PWA 版の .heatmap-scroll の padding: 4px。今日の外枠が切れないように）。</summary>
    public const double Padding = 4;

    /// <summary>左の曜日の列の幅。</summary>
    public const double WeekdayColumnWidth = 28;

    /// <summary>上の月の見出しの行の高さ。</summary>
    public const double MonthRowHeight = 16;

    /// <summary>月・曜日の見出しの文字の大きさ（PWA 版の font-size: 0.7rem）。</summary>
    public const double LabelFontSize = 11;

    /// <summary>最後の列の月の見出しのために右にとる幅（最後の列の左端から）。</summary>
    public const double MonthLabelMinWidth = 36;

    /// <summary>未来の日（今年の今日より先）のマスの不透明度（薄く表示する）。</summary>
    public const double FutureOpacity = 0.4;

    private const int DaysPerWeek = 7;

    /// <summary>今日の外枠の色（PWA 版の var(--text)）。</summary>
    public static ThemeColor TodayOutline => AppPalette.Text;

    /// <summary>月・曜日の見出しの色（PWA 版の var(--text-muted)）。</summary>
    public static ThemeColor LabelColor => AppPalette.TextMuted;

    /// <summary>描画領域の高さ（月の見出し＋7行）。</summary>
    public static double Height => Padding + MonthRowHeight + Gap + (DaysPerWeek * CellSize) + ((DaysPerWeek - 1) * Gap) + Padding;

    /// <summary>状態ごとのマスの色。「出た」「ちょっと出た」以外は未記録の色。凡例も同じ色。</summary>
    public static ThemeColor ColorOf(RecordStatus status) => status switch
    {
        RecordStatus.Done => AppPalette.Accent,
        RecordStatus.Little => AppPalette.CellLittle,
        _ => AppPalette.CellNone,
    };

    /// <summary>マスの不透明度（未来の日は薄く）。</summary>
    public static double OpacityOf(bool isFuture) => isFuture ? FutureOpacity : 1;

    /// <summary>マスの左上（列＝週、行＝曜日 0＝日曜〜6＝土曜）。</summary>
    public static (double X, double Y) CellOrigin(int column, int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, DaysPerWeek);

        var x = Padding + WeekdayColumnWidth + Gap + (column * (CellSize + Gap));
        var y = Padding + MonthRowHeight + Gap + (row * (CellSize + Gap));
        return (x, y);
    }

    /// <summary>行の縦の中心（曜日の見出しを置く）。</summary>
    public static double RowCenterY(int row) => CellOrigin(0, row).Y + (CellSize / 2);

    /// <summary>描画領域の幅（列の数から。最後の列の月の見出しのぶんの余白を含む）。</summary>
    public static double Width(int columns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        var lastX = CellOrigin(columns - 1, 0).X;
        return lastX + Math.Max(MonthLabelMinWidth, CellSize + OutlineOffset + OutlineWidth) + Padding;
    }

    /// <summary>
    /// 横スクロールのずらし量の最大（右端＝12月を見せる位置）。全体が見えるとき・見える幅がまだ決まっていないときは 0。
    /// </summary>
    public static double ScrollOffsetToEnd(int columns, double viewportWidth)
    {
        if (viewportWidth <= 0)
        {
            return 0;
        }
        return Math.Max(0, Width(columns) - viewportWidth);
    }
}
