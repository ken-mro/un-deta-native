using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// ヒートマップの横スクロールの位置を、回転・開閉・分割表示などで見える幅が変わっても保つ（SPEC「折りたたみ端末・大画面・回転」:
/// 実行中のサイズ変化に状態を保ったまま追従する）。位置は「右端（最新の週）からの距離」として覚え、
/// 幅が変わったらその距離が同じになるようにずらし直す。最初・日付が変わって列が増えたときは最新の週を見せる。
/// </summary>
public sealed class HeatmapScrollAnchorTests
{
    private const int Columns = 53;
    private static readonly double Content = HeatmapCellAppearance.Width(Columns);

    [Fact]
    public void First_arrange_shows_latest_week()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Equal(Content - 300, anchor.Arrange(Columns, 300));
        Assert.Equal(0, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Arrange_does_nothing_until_width_is_known()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Null(anchor.Arrange(Columns, 0));
        Assert.Null(anchor.Arrange(Columns, -1));
        Assert.Null(anchor.Arrange(0, 300));
        // 大きさが決まった最初の1回で最新の週へ
        Assert.Equal(Content - 300, anchor.Arrange(Columns, 300));
    }

    [Fact]
    public void Arrange_with_same_size_does_nothing()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);

        Assert.Null(anchor.Arrange(Columns, 300));
    }

    [Fact]
    public void Width_change_keeps_showing_latest_week_when_at_end()
    {
        // 前回の申し送り: 回転・幅の変更の後に最新の週が見えていなかった
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);

        Assert.Equal(Content - 500, anchor.Arrange(Columns, 500));
        Assert.Equal(Content - 200, anchor.Arrange(Columns, 200));
        Assert.Equal(0, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Width_change_keeps_user_position_from_right_end()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);

        // ユーザーが 120 だけ過去へ戻した
        anchor.Scrolled(Columns, 300, Content - 300 - 120);
        Assert.Equal(120, anchor.DistanceFromEnd);

        // 幅が広がっても狭まっても、右端から 120 の位置を保つ
        Assert.Equal(Content - 500 - 120, anchor.Arrange(Columns, 500));
        Assert.Equal(Content - 250 - 120, anchor.Arrange(Columns, 250));
        Assert.Equal(120, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Offset_is_clamped_when_whole_grid_fits()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);
        anchor.Scrolled(Columns, 300, 0); // いちばん古い週まで戻した

        // 全体が見える幅ならずらさない
        Assert.Equal(0, anchor.Arrange(Columns, Content + 50));
        // 狭くなったら、覚えている距離（左端）で戻す。ずらし量は 0 未満にしない
        Assert.Equal(0, anchor.Arrange(Columns, 300));
    }

    [Fact]
    public void Scroll_reported_for_a_stale_size_is_ignored()
    {
        // 大きさが変わる途中（まだ Arrange していない幅）で OS が位置を詰めたときの通知で、覚えた距離を壊さない
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);
        anchor.Scrolled(Columns, 300, Content - 300 - 80);

        anchor.Scrolled(Columns, 600, 0);
        anchor.Scrolled(Columns + 1, 300, 0);

        Assert.Equal(80, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Scroll_before_first_arrange_is_ignored()
    {
        var anchor = new HeatmapScrollAnchor();

        anchor.Scrolled(Columns, 300, 0);

        Assert.Equal(0, anchor.DistanceFromEnd);
        Assert.Equal(Content - 300, anchor.Arrange(Columns, 300));
    }

    [Fact]
    public void Scroll_past_ends_is_clamped()
    {
        // iOS のバウンスなどで範囲外の位置が来ても、距離は 0〜最大に収める
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);

        anchor.Scrolled(Columns, 300, Content); // 右端より先
        Assert.Equal(0, anchor.DistanceFromEnd);

        anchor.Scrolled(Columns, 300, -40); // 左端より先
        Assert.Equal(Content - 300, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Subpixel_distance_counts_as_latest_week()
    {
        // 端数の丸めで右端にわずかに届かない位置は、最新の週を見ているものとして扱う
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);

        anchor.Scrolled(Columns, 300, Content - 300 - 0.6);

        Assert.Equal(0, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Column_change_returns_to_latest_week()
    {
        // 日付が変わって列が増えたら、もう一度最新の週を見せる（これまでと同じ）
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);
        anchor.Scrolled(Columns, 300, 0);

        var content = HeatmapCellAppearance.Width(Columns + 1);
        Assert.Equal(content - 300, anchor.Arrange(Columns + 1, 300));
        Assert.Equal(0, anchor.DistanceFromEnd);
    }

    [Fact]
    public void Reset_returns_to_latest_week_on_next_arrange()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300);
        anchor.Scrolled(Columns, 300, 0);

        anchor.Reset();

        Assert.Equal(0, anchor.DistanceFromEnd);
        Assert.Equal(Content - 300, anchor.Arrange(Columns, 300));
    }
}
