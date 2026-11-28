namespace UnDeta.Core.Theme;

/// <summary>
/// ヒートマップの横スクロールの位置（SPEC「機能」5: 1年ごとの表示、SPEC「折りたたみ端末・大画面・回転」: サイズが変わっても位置を保つ）。
/// 最初の位置は、今年なら今日の列が右端に見える位置（今日が見える）、過去の年なら1月（左端）。
/// 位置は「最初の位置からの距離」として覚え、見える幅が変わったらその距離が同じになるずらし量を返す
/// （今年は今日の列からの距離、過去の年は1月からの距離が保たれる）。
/// 今日の列・列の数が変わったとき（日付が変わった）と <see cref="Reset"/>（年を切り替えた）の後は最初の位置に戻す。
/// App は大きさ・列・今日の列が変わるたびに <see cref="Arrange"/> を呼んで返った量だけずらし、スクロールの通知を <see cref="Scrolled"/> に渡すだけ。
/// </summary>
public sealed class HeatmapScrollAnchor
{
    /// <summary>これより最初の位置に近い位置は、最初の位置を見ているものとして扱う（端数の丸め）。</summary>
    public const double StartTolerance = 1;

    private int _columns;
    private double _viewportWidth;
    private int? _focusColumn;

    /// <summary>最初の位置からの距離（右へ進めたら正、左＝過去へ戻したら負）。0 は最初の位置。</summary>
    public double DistanceFromStart { get; private set; }

    /// <summary>
    /// 大きさ・列の数・今日の列（今年でなければ null）が変わったときに呼ぶ。
    /// ずらすべき量を返す（前回と同じ・大きさがまだ決まっていないときは null）。
    /// </summary>
    public double? Arrange(int columns, double viewportWidth, int? focusColumn)
    {
        if (columns <= 0 || viewportWidth <= 0)
        {
            return null;
        }
        if (columns == _columns && viewportWidth == _viewportWidth && focusColumn == _focusColumn)
        {
            return null;
        }
        if (_columns != 0 && (columns != _columns || focusColumn != _focusColumn))
        {
            // 日付が変わって今日の列・列の数が変わった: 最初の位置（今日）を見せる
            DistanceFromStart = 0;
        }

        _columns = columns;
        _viewportWidth = viewportWidth;
        _focusColumn = focusColumn;
        return Math.Clamp(StartOffset() + DistanceFromStart, 0, MaxOffset());
    }

    /// <summary>
    /// スクロールの通知。最後に <see cref="Arrange"/> した大きさ・列のときだけ位置を覚える
    /// （大きさが変わる途中で OS が位置を詰めたときの通知で、覚えた位置を壊さないため）。
    /// </summary>
    public void Scrolled(int columns, double viewportWidth, double scrollX)
    {
        if (_columns == 0 || columns != _columns || viewportWidth != _viewportWidth)
        {
            return;
        }

        var offset = Math.Clamp(scrollX, 0, MaxOffset());
        var distance = offset - StartOffset();
        DistanceFromStart = Math.Abs(distance) < StartTolerance ? 0 : distance;
    }

    /// <summary>次の <see cref="Arrange"/> で最初の位置を見せる（年を切り替えたとき）。</summary>
    public void Reset()
    {
        _columns = 0;
        _viewportWidth = 0;
        _focusColumn = null;
        DistanceFromStart = 0;
    }

    /// <summary>最初の位置: 今年は今日の列が右端に見える位置、過去の年は 0（1月）。</summary>
    private double StartOffset() => _focusColumn is { } focus
        ? Math.Clamp(HeatmapCellAppearance.Width(focus + 1) - _viewportWidth, 0, MaxOffset())
        : 0;

    private double MaxOffset() => HeatmapCellAppearance.ScrollOffsetToEnd(_columns, _viewportWidth);
}
