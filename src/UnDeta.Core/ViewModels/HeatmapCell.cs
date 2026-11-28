using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.ViewModels;

/// <summary>ヒートマップの1マス（表示中の年の1日分）。見るだけなので読み上げ・操作は持たない。</summary>
/// <param name="Date">その日。</param>
/// <param name="Column">列（週。0＝いちばん古い週）。</param>
/// <param name="Row">行（0＝日曜 〜 6＝土曜）。</param>
/// <param name="Status">状態（「出た」「ちょっと出た」以外は未記録）。</param>
/// <param name="IsToday">今日か（外枠で示す）。</param>
/// <param name="IsFuture">今日より先の日か（薄く表示する）。</param>
public sealed record HeatmapCell(DateOnly Date, int Column, int Row, RecordStatus Status, bool IsToday, bool IsFuture)
{
    /// <summary>マスの色。</summary>
    public ThemeColor Color => HeatmapCellAppearance.ColorOf(Status);

    /// <summary>マスの不透明度（未来の日は薄く）。</summary>
    public double Opacity => HeatmapCellAppearance.OpacityOf(IsFuture);
}

/// <summary>列の上の月の見出し。</summary>
/// <param name="Column">見出しを置く列（その月の1日を含む週）。</param>
/// <param name="Text">見出しの文字。</param>
public sealed record HeatmapMonthHeader(int Column, string Text);

/// <summary>凡例の1項目。</summary>
/// <param name="Status">状態。</param>
/// <param name="Text">文字。</param>
public sealed record HeatmapLegendItem(RecordStatus Status, string Text)
{
    /// <summary>見本の色（マスと同じ）。</summary>
    public ThemeColor Color => HeatmapCellAppearance.ColorOf(Status);
}
