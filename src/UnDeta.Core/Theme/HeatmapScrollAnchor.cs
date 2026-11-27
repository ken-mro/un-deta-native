namespace UnDeta.Core.Theme;

/// <summary>
/// ヒートマップの横スクロールの位置を、見える幅が変わっても保つ（回転・開閉・分割表示）。
/// 位置は「右端（最新の週）からの距離」として覚え、幅が変わったらその距離が同じになるずらし量を返す。
/// 最初に大きさが決まったとき・日付が変わって列が増えたとき・<see cref="Reset"/> の後は最新の週を見せる。
/// App は大きさ・列が変わるたびに <see cref="Arrange"/> を呼んで返った量だけずらし、スクロールの通知を <see cref="Scrolled"/> に渡すだけ。
/// </summary>
public sealed class HeatmapScrollAnchor
{
    /// <summary>これより右端に近い位置は、最新の週を見ているものとして扱う（端数の丸め）。</summary>
    public const double EndTolerance = 1;

    private int _columns;
    private double _viewportWidth;

    /// <summary>右端（最新の週）からの距離。0 は最新の週が右端に見えている状態。</summary>
    public double DistanceFromEnd { get; private set; }

    /// <summary>
    /// 大きさ・列の数が変わったときに呼ぶ。ずらすべき量を返す（前回と同じ・大きさがまだ決まっていないときは null）。
    /// </summary>
    public double? Arrange(int columns, double viewportWidth)
    {
        if (columns <= 0 || viewportWidth <= 0)
        {
            return null;
        }
        if (columns == _columns && viewportWidth == _viewportWidth)
        {
            return null;
        }
        if (_columns != 0 && columns != _columns)
        {
            // 日付が変わって列が増えた（減った）: 新しい週を見せる
            DistanceFromEnd = 0;
        }

        _columns = columns;
        _viewportWidth = viewportWidth;
        var max = MaxOffset(columns, viewportWidth);
        return Math.Clamp(max - DistanceFromEnd, 0, max);
    }

    /// <summary>
    /// スクロールの通知。最後に <see cref="Arrange"/> した大きさ・列のときだけ位置を覚える
    /// （大きさが変わる途中で OS が位置を詰めたときの通知で、覚えた距離を壊さないため）。
    /// </summary>
    public void Scrolled(int columns, double viewportWidth, double scrollX)
    {
        if (_columns == 0 || columns != _columns || viewportWidth != _viewportWidth)
        {
            return;
        }

        var max = MaxOffset(columns, viewportWidth);
        var distance = Math.Clamp(max - scrollX, 0, max);
        DistanceFromEnd = distance < EndTolerance ? 0 : distance;
    }

    /// <summary>次の <see cref="Arrange"/> で最新の週を見せる（表示する内容が替わったとき）。</summary>
    public void Reset()
    {
        _columns = 0;
        _viewportWidth = 0;
        DistanceFromEnd = 0;
    }

    private static double MaxOffset(int columns, double viewportWidth) =>
        HeatmapCellAppearance.ScrollOffsetToEnd(columns, viewportWidth);
}
