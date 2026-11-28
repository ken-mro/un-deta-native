namespace UnDeta.Core.Layout;

/// <summary>
/// ウィンドウの幅・高さ（dp / pt）から決まるレイアウト。値が等しければ画面を組み直す必要はない
/// （<c>Window.SizeChanged</c> で <see cref="For"/> を呼び、前回と違うときだけ反映する）。
/// </summary>
/// <param name="WidthClass">幅による区分。</param>
/// <param name="IsShortLandscape">高さ &lt; <see cref="ShortHeight"/> の横向き（幅 &gt; 高さ）。</param>
public readonly record struct AdaptiveLayout(LayoutWidthClass WidthClass, bool IsShortLandscape)
{
    /// <summary>Medium になる最小の幅。これ未満は Compact。</summary>
    public const double MediumMinWidth = 600;

    /// <summary>Expanded になる最小の幅。</summary>
    public const double ExpandedMinWidth = 840;

    /// <summary>これ未満の高さの横向きを「低い横向き」とする。</summary>
    public const double ShortHeight = 480;

    /// <summary>
    /// 1列の画面（バックアップ・このアプリについて・規約など）の内容の最大幅（中央寄せ）。
    /// ホームは 2026-11-29 の改訂で Medium も2列になったので、ホームでは使わない。
    /// </summary>
    public const double MediumContentMaxWidth = 560;

    /// <summary>2列（Medium・Expanded）の間のすき間（開いた折りたたみ端末でヒンジがここに来るよう 24 以上）。</summary>
    public const double ExpandedColumnGap = 24;

    /// <summary>列の数（Compact は 1、Medium・Expanded は 2）。</summary>
    public int ColumnCount => WidthClass == LayoutWidthClass.Compact ? 1 : 2;

    /// <summary>2列表示か。2列は常に同じ幅。</summary>
    public bool IsTwoColumn => ColumnCount == 2;

    /// <summary>ホームの内容の最大幅。null は幅いっぱい（どの区分でも幅いっぱい。2列は同じ幅で分ける）。</summary>
    public double? ContentMaxWidth => null;

    /// <summary>列の間のすき間（1列なら 0）。</summary>
    public double ColumnGap => IsTwoColumn ? ExpandedColumnGap : 0;

    /// <summary>記録ボタンを横に並べるか（低い横向きのとき。スクロールせずに届きやすくする）。</summary>
    public bool ButtonsHorizontal => IsShortLandscape;

    /// <summary>
    /// 幅・高さからレイアウトを決める。大きさが分からない値（レイアウト前の -1、0 以下、NaN、無限大）は、
    /// 幅なら Compact、高さなら「低い横向きではない」として扱う（例外を投げない）。
    /// </summary>
    public static AdaptiveLayout For(double width, double height)
    {
        var widthKnown = IsKnown(width);
        var widthClass = !widthKnown ? LayoutWidthClass.Compact
            : width >= ExpandedMinWidth ? LayoutWidthClass.Expanded
            : width >= MediumMinWidth ? LayoutWidthClass.Medium
            : LayoutWidthClass.Compact;
        var isShortLandscape = widthKnown && IsKnown(height) && height < ShortHeight && width > height;
        return new AdaptiveLayout(widthClass, isShortLandscape);
    }

    private static bool IsKnown(double size) => double.IsFinite(size) && size > 0;
}
