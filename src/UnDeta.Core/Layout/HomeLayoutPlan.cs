namespace UnDeta.Core.Layout;

/// <summary>Grid 上の位置（行・列・列の結合数）。</summary>
public readonly record struct GridPlacement(int Row, int Column, int ColumnSpan);

/// <summary>
/// ホームの組み方。<see cref="AdaptiveLayout"/> から、3つの区画
/// （<see cref="Primary"/>＝今日・ボタン・N日、<see cref="Secondary"/>＝カレンダー・ヒートマップ、<see cref="Footer"/>＝導線）の
/// Grid 上の位置、内容の最大幅、列のすき間、記録ボタンの並べ方を決める。画面はこれをそのまま当てるだけ。
/// 値が等しければ組み直す必要はない。
/// </summary>
public readonly record struct HomeLayoutPlan(
    int ColumnCount,
    double ColumnGap,
    double MaxWidth,
    GridPlacement Primary,
    GridPlacement Secondary,
    GridPlacement Footer,
    bool RecordButtonsHorizontal,
    double DoneCharacterWidth)
{
    /// <summary>画面の左右の余白。</summary>
    public const double PagePadding = 20;

    /// <summary>1列の画面の最大幅（余白込み）。内容の幅は <see cref="AdaptiveLayout.MediumContentMaxWidth"/>。</summary>
    public const double PageMaxWidth = AdaptiveLayout.MediumContentMaxWidth + (2 * PagePadding);

    /// <summary>「出た」のキャラクターの幅（PWA 版と同じ）。</summary>
    public const double DoneCharacterWidthNormal = 200;

    /// <summary>低い横向きでの「出た」のキャラクターの幅（ボタンを横に並べて高さを抑える）。</summary>
    public const double DoneCharacterWidthShort = 140;

    public static HomeLayoutPlan For(AdaptiveLayout layout)
    {
        var maxWidth = layout.ContentMaxWidth is { } content ? content + (2 * PagePadding) : double.PositiveInfinity;
        var twoColumn = layout.IsTwoColumn;
        return new HomeLayoutPlan(
            ColumnCount: layout.ColumnCount,
            ColumnGap: layout.ColumnGap,
            MaxWidth: maxWidth,
            Primary: new GridPlacement(0, 0, 1),
            Secondary: twoColumn ? new GridPlacement(0, 1, 1) : new GridPlacement(1, 0, 1),
            Footer: twoColumn ? new GridPlacement(1, 0, 2) : new GridPlacement(2, 0, 1),
            RecordButtonsHorizontal: layout.ButtonsHorizontal,
            DoneCharacterWidth: layout.ButtonsHorizontal ? DoneCharacterWidthShort : DoneCharacterWidthNormal);
    }

    /// <summary>
    /// ウィンドウ幅 <paramref name="windowWidth"/> での内容の左端・すき間の始まりと終わり・右端（中央寄せ・左右の余白込み）。
    /// 1列ならすき間の始まりと終わりは同じ位置。開いた折りたたみ端末のヒンジ（ウィンドウの中央）がすき間に来ることの確認用。
    /// </summary>
    public (double Left, double GapStart, double GapEnd, double Right) ColumnBounds(double windowWidth)
    {
        var outer = Math.Min(windowWidth, MaxWidth);
        var left = ((windowWidth - outer) / 2) + PagePadding;
        var right = windowWidth - left;
        var column = (right - left - ColumnGap) / ColumnCount;
        var gapStart = left + column;
        var gapEnd = gapStart + ColumnGap;
        return (left, gapStart, gapEnd, right);
    }
}
