using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// ヒートマップの横スクロールの位置（SPEC「機能」5 の改訂: 1年ごとの表示、SPEC「折りたたみ端末・大画面・回転」:
/// 実行中のサイズ変化に状態を保ったまま追従する）。
/// 最初の位置は、今年なら今日の列が右端に見える位置（今日が見える）、過去の年なら1月（左端）。
/// 位置は「最初の位置からの距離」として覚え、見える幅が変わったらその距離が同じになるようにずらし直す。
/// 今日の列・列の数が変わったとき（日付が変わった）と <see cref="HeatmapScrollAnchor.Reset"/>（年を切り替えた）の後は最初の位置に戻す。
/// （旧仕様の「右端＝最新の週からの距離」のテストは、この仕様に合わせて改めた）
/// </summary>
public sealed class HeatmapScrollAnchorTests
{
    private const int Columns = 53;
    private const int TodayColumn = 47; // 2026-11-27 の列（1月1日は木曜で最初の列）
    private static readonly double Content = HeatmapCellAppearance.Width(Columns);
    private static readonly double TodayEnd = HeatmapCellAppearance.Width(TodayColumn + 1);

    [Fact]
    public void First_arrange_in_the_current_year_shows_today_at_the_right_edge()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Equal(TodayEnd - 300, anchor.Arrange(Columns, 300, TodayColumn));
        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void First_arrange_in_a_past_year_shows_january()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Equal(0, anchor.Arrange(Columns, 300, null));
    }

    [Fact]
    public void Today_early_in_the_year_does_not_scroll()
    {
        // 今日の列が最初から見えているなら、ずらさない（0 未満にしない）
        var anchor = new HeatmapScrollAnchor();

        Assert.Equal(0, anchor.Arrange(Columns, 300, 2));
    }

    [Fact]
    public void Today_in_the_last_column_scrolls_to_the_end()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Equal(Content - 300, anchor.Arrange(Columns, 300, Columns - 1));
    }

    [Fact]
    public void Arrange_does_nothing_until_width_is_known()
    {
        var anchor = new HeatmapScrollAnchor();

        Assert.Null(anchor.Arrange(Columns, 0, TodayColumn));
        Assert.Null(anchor.Arrange(Columns, -1, TodayColumn));
        Assert.Null(anchor.Arrange(0, 300, TodayColumn));
        // 大きさが決まった最初の1回で今日の列へ
        Assert.Equal(TodayEnd - 300, anchor.Arrange(Columns, 300, TodayColumn));
    }

    [Fact]
    public void Arrange_with_same_size_does_nothing()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);

        Assert.Null(anchor.Arrange(Columns, 300, TodayColumn));
    }

    [Fact]
    public void Width_change_keeps_today_visible()
    {
        // 回転・開閉で幅が変わっても、今日の列が右端に見える位置を保つ
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);

        Assert.Equal(TodayEnd - 500, anchor.Arrange(Columns, 500, TodayColumn));
        Assert.Equal(TodayEnd - 200, anchor.Arrange(Columns, 200, TodayColumn));
        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void Width_change_keeps_january_in_a_past_year()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, null);

        Assert.Equal(0, anchor.Arrange(Columns, 500, null));
        Assert.Equal(0, anchor.Arrange(Columns, 200, null));
    }

    [Fact]
    public void Width_change_keeps_user_position_relative_to_today()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);

        // ユーザーが 120 だけ過去へ戻した
        anchor.Scrolled(Columns, 300, TodayEnd - 300 - 120);
        Assert.Equal(-120, anchor.DistanceFromStart);

        Assert.Equal(TodayEnd - 500 - 120, anchor.Arrange(Columns, 500, TodayColumn));
        Assert.Equal(TodayEnd - 250 - 120, anchor.Arrange(Columns, 250, TodayColumn));
    }

    [Fact]
    public void Width_change_keeps_user_position_in_a_past_year()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, null);

        anchor.Scrolled(Columns, 300, 200); // 先の月へ進めた
        Assert.Equal(200, anchor.DistanceFromStart);

        Assert.Equal(200, anchor.Arrange(Columns, 500, null));
        Assert.Equal(200, anchor.Arrange(Columns, 250, null));
    }

    [Fact]
    public void Offset_is_clamped_when_whole_grid_fits()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);
        anchor.Scrolled(Columns, 300, 0); // 1月まで戻した

        // 全体が見える幅ならずらさない
        Assert.Equal(0, anchor.Arrange(Columns, Content + 50, TodayColumn));
        // 狭くなったら、覚えている位置（1月）で戻す。ずらし量は 0 未満にしない
        Assert.Equal(0, anchor.Arrange(Columns, 300, TodayColumn));
    }

    [Fact]
    public void Our_own_scroll_report_does_not_move_the_anchor()
    {
        // ずらした結果の通知（同じ位置）は、ユーザーの操作として覚えない
        var anchor = new HeatmapScrollAnchor();
        var offset = anchor.Arrange(Columns, 300, TodayColumn)!.Value;

        anchor.Scrolled(Columns, 300, offset);

        Assert.Equal(0, anchor.DistanceFromStart);
        Assert.Equal(TodayEnd - 500, anchor.Arrange(Columns, 500, TodayColumn));
    }

    [Fact]
    public void Scroll_reported_for_a_stale_size_is_ignored()
    {
        // 大きさが変わる途中（まだ Arrange していない幅）で OS が位置を詰めたときの通知で、覚えた位置を壊さない
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);
        anchor.Scrolled(Columns, 300, TodayEnd - 300 - 80);

        anchor.Scrolled(Columns, 600, 0);
        anchor.Scrolled(Columns + 1, 300, 0);

        Assert.Equal(-80, anchor.DistanceFromStart);
    }

    [Fact]
    public void Scroll_before_first_arrange_is_ignored()
    {
        var anchor = new HeatmapScrollAnchor();

        anchor.Scrolled(Columns, 300, 0);

        Assert.Equal(0, anchor.DistanceFromStart);
        Assert.Equal(TodayEnd - 300, anchor.Arrange(Columns, 300, TodayColumn));
    }

    [Fact]
    public void Scroll_past_ends_is_clamped()
    {
        // iOS のバウンスなどで範囲外の位置が来ても、0〜最大に収めてから覚える
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, null);

        anchor.Scrolled(Columns, 300, Content); // 右端より先
        Assert.Equal(Content - 300, anchor.DistanceFromStart);

        anchor.Scrolled(Columns, 300, -40); // 左端より先
        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void Subpixel_distance_counts_as_the_start_position()
    {
        // 端数の丸めで最初の位置にわずかに届かない位置は、最初の位置を見ているものとして扱う
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);
        anchor.Scrolled(Columns, 300, TodayEnd - 300 - 50);

        anchor.Scrolled(Columns, 300, TodayEnd - 300 - 0.6);

        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void Today_moving_to_the_next_column_returns_to_today()
    {
        // 日付が変わって今日が次の週の列に移ったら、もう一度今日を見せる
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, TodayColumn);
        anchor.Scrolled(Columns, 300, 0);

        Assert.Equal(HeatmapCellAppearance.Width(TodayColumn + 2) - 300, anchor.Arrange(Columns, 300, TodayColumn + 1));
        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void Column_count_change_returns_to_the_start_position()
    {
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, null);
        anchor.Scrolled(Columns, 300, 100);

        Assert.Equal(0, anchor.Arrange(Columns + 1, 300, null));
        Assert.Equal(0, anchor.DistanceFromStart);
    }

    [Fact]
    public void Reset_returns_to_the_start_position_on_next_arrange()
    {
        // 年を切り替えたら（列の数が同じでも）最初の位置から
        var anchor = new HeatmapScrollAnchor();
        anchor.Arrange(Columns, 300, null);
        anchor.Scrolled(Columns, 300, 100);

        anchor.Reset();

        Assert.Equal(0, anchor.DistanceFromStart);
        Assert.Equal(0, anchor.Arrange(Columns, 300, null));
        anchor.Reset();
        Assert.Equal(TodayEnd - 300, anchor.Arrange(Columns, 300, TodayColumn));
    }
}
