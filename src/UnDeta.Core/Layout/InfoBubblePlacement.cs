namespace UnDeta.Core.Layout;

/// <summary>
/// 「ⓘ」の吹き出しの位置（欄の中の座標）。ⓘ の真下に矢印を置き、吹き出しは欄の幅からはみ出さないよう左右を寄せる。
/// </summary>
/// <param name="Left">吹き出しの左端（欄の左端から）。</param>
/// <param name="Width">吹き出しの幅（<see cref="MaxWidth"/> と欄の幅の小さい方）。</param>
/// <param name="ArrowLeft">矢印の左端（吹き出しの左端から）。</param>
public readonly record struct InfoBubblePlacement(double Left, double Width, double ArrowLeft)
{
    /// <summary>吹き出しの最大幅（読みやすい行の長さ）。</summary>
    public const double MaxWidth = 320;

    /// <summary>矢印（45° 回した正方形）の一辺。</summary>
    public const double ArrowSize = 12;

    /// <summary>吹き出しの角丸の半径（矢印はこの内側に置く）。</summary>
    public const double CornerRadius = 12;

    /// <summary>
    /// 欄の幅 <paramref name="containerWidth"/> と ⓘ の中心の位置 <paramref name="anchorCenterX"/> から決める。
    /// 大きさが分からない値（レイアウト前の 0 以下・NaN）でも例外を投げない。
    /// </summary>
    public static InfoBubblePlacement For(double containerWidth, double anchorCenterX)
    {
        var container = double.IsFinite(containerWidth) && containerWidth > 0 ? containerWidth : 0;
        var anchor = double.IsFinite(anchorCenterX) ? Math.Clamp(anchorCenterX, 0, container) : 0;
        var width = Math.Min(MaxWidth, container);
        var left = Math.Clamp(anchor - (width / 2), 0, container - width);
        var arrowMin = CornerRadius;
        var arrowMax = Math.Max(arrowMin, width - CornerRadius - ArrowSize);
        var arrowLeft = Math.Clamp(anchor - left - (ArrowSize / 2), arrowMin, arrowMax);
        return new InfoBubblePlacement(left, width, arrowLeft);
    }
}
