using UnDeta.Core.Theme;

namespace UnDeta.Core.Layout;

/// <summary>
/// カレンダーのマスの押せる範囲（SPEC「機能」4: マスは 44pt（iOS）／48dp（Android）以上）。
/// マスのグリッドにすき間をとらず（<see cref="CellSpacing"/> = 0）、マス全体をボタン（押せる範囲）にして、
/// 見た目の塗り・枠・今日の外枠はその内側に <see cref="VisualInset"/> の余白をとって描く。
/// これで見た目（マスの高さ 48・すき間 4）は変えずに、すき間と外枠のぶんまで押せる範囲になる。
/// 幅は7等分なので画面の幅しだい（幅 390pt の iPhone で約 45pt、411dp の Android で約 48dp。それより狭い端末では下回る）。
/// </summary>
public static class CalendarTapTarget
{
    /// <summary>iOS の押せる範囲の目安（pt）。</summary>
    public const double IosMinimum = 44;

    /// <summary>Android の押せる範囲の目安（dp）。</summary>
    public const double AndroidMinimum = 48;

    /// <summary>カレンダーを囲むカード（Styles.xaml の Card）の内側の余白。</summary>
    public const double CardPadding = 16;

    /// <summary>カードの枠の太さ。</summary>
    public const double CardStroke = 1;

    /// <summary>マスのグリッドのすき間（すき間はマスの内側の余白で見せる）。</summary>
    public const double CellSpacing = 0;

    /// <summary>押せる範囲の内側に、見た目のマスをどれだけ離して描くか（両隣で PWA 版の gap 4 になる）。</summary>
    public const double VisualInset = CalendarCellAppearance.Gap / 2;

    /// <summary>今日の外枠（太さ 2、マスから 1 離す）のぶんの余白。今日以外も同じ大きさの透明な枠で揃える。</summary>
    public const double OutlineInset = CalendarCellAppearance.OutlineWidth + 1;

    /// <summary>押せる範囲の高さ。見た目のマスの高さは <see cref="CalendarCellAppearance.MinimumHeight"/> のまま。</summary>
    public const double TapHeight = CalendarCellAppearance.MinimumHeight + 2 * (VisualInset + OutlineInset);

    /// <summary>
    /// ウィンドウの幅から、ホームのカレンダーのマスを並べるグリッドの幅を求める
    /// （左右の余白・2列（Medium・Expanded）では片側の列、を <see cref="HomeLayoutPlan"/> と同じに計算し、カードの余白と枠を引く）。
    /// 2列で幅 600〜840 のときは 48dp を下回る（SPEC で許されている。高さ <see cref="TapHeight"/> は保つ）。
    /// </summary>
    public static double GridWidth(double windowWidth)
    {
        var layout = AdaptiveLayout.For(windowWidth, double.MaxValue);
        var (left, gapStart, _, _) = HomeLayoutPlan.For(layout).ColumnBounds(windowWidth);
        return Math.Max(gapStart - left - 2 * (CardPadding + CardStroke), 0);
    }

    /// <summary>ウィンドウの幅での、1マスの押せる幅（グリッドの7等分）。</summary>
    public static double TapWidth(double windowWidth) => (GridWidth(windowWidth) - 6 * CellSpacing) / 7;
}
