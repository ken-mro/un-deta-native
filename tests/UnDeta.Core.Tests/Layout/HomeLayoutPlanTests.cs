using UnDeta.Core.Layout;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// ホームの組み方（SPEC「折りたたみ端末・大画面・回転」）: AdaptiveLayout から、
/// 3つの区画（Primary＝今日・ボタン・N日 / Secondary＝カレンダー・ヒートマップ / Footer＝バックアップ・このアプリについての導線）の
/// Grid 上の位置、内容の最大幅、列のすき間、記録ボタンの並べ方、右の列のタブを出すかを決める。画面（MainPage）はこれをそのまま当てるだけ。
/// 1列（Compact）は上から Primary・Secondary・Footer。2列（Medium・Expanded）は左に Primary と Footer、右に Secondary（タブで切り替え）。
/// </summary>
public class HomeLayoutPlanTests
{
    private static HomeLayoutPlan PlanFor(double width, double height) =>
        HomeLayoutPlan.For(AdaptiveLayout.For(width, height));

    [Fact]
    public void Page_width_constants_give_medium_content_width_of_560()
    {
        Assert.Equal(20, HomeLayoutPlan.PagePadding);
        Assert.Equal(AdaptiveLayout.MediumContentMaxWidth + (2 * HomeLayoutPlan.PagePadding), HomeLayoutPlan.PageMaxWidth);
    }

    [Theory]
    [InlineData(320, 640)]
    [InlineData(390, 844)]
    [InlineData(599, 900)]
    public void Compact_is_one_column_full_width_in_spec_order(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.Equal(1, plan.ColumnCount);
        Assert.Equal(0, plan.ColumnGap);
        Assert.Equal(double.PositiveInfinity, plan.MaxWidth);
        Assert.Equal(new GridPlacement(0, 0, 1), plan.Primary);
        Assert.Equal(new GridPlacement(1, 0, 1), plan.Secondary);
        Assert.Equal(new GridPlacement(2, 0, 1), plan.Footer);
        Assert.Equal(3, plan.RowCount);
        Assert.False(plan.LastRowFills);
        Assert.False(plan.ShowTabs);
        Assert.True(plan.ShowSectionHeadings);
    }

    [Theory]
    [InlineData(600, 900)]
    [InlineData(700, 1000)] // 開いた Galaxy Z Fold 程度
    [InlineData(839, 900)]
    [InlineData(840, 900)]
    [InlineData(1024, 1366)]
    [InlineData(1400, 900)]
    public void Two_columns_put_home_and_links_left_and_tabs_right(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.Equal(2, plan.ColumnCount);
        Assert.True(plan.ColumnGap >= 24);
        Assert.Equal(double.PositiveInfinity, plan.MaxWidth);
        Assert.Equal(new GridPlacement(0, 0, 1), plan.Primary);
        // 導線は左の列のホームのすぐ下（右の列が長くても、2行目の残りを右の列に充てて導線は上に詰める）
        Assert.Equal(new GridPlacement(1, 0, 1), plan.Footer);
        Assert.Equal(new GridPlacement(0, 1, 1, RowSpan: 2), plan.Secondary);
        Assert.Equal(2, plan.RowCount);
        Assert.True(plan.LastRowFills);
        Assert.True(plan.ShowTabs);
        // タブの名前と同じなので、カードの見出しの文字は出さない（ⓘ はカードの右上に残す）
        Assert.False(plan.ShowSectionHeadings);
    }

    [Theory]
    [InlineData(600)]
    [InlineData(700)]
    [InlineData(839)]
    [InlineData(840)]
    [InlineData(841)]
    [InlineData(1024)]
    [InlineData(1400)]
    public void Two_columns_are_equal_and_window_center_falls_in_the_gap(double width)
    {
        // 本のように開いた折りたたみ端末では、ヒンジはウィンドウの中央に来る
        var plan = PlanFor(width, 700);

        var (left, gapStart, gapEnd, right) = plan.ColumnBounds(width);

        Assert.Equal(gapStart - left, right - gapEnd, 6);
        Assert.True(gapEnd - gapStart >= 24);
        Assert.InRange(width / 2, gapStart, gapEnd);
        Assert.Equal(HomeLayoutPlan.PagePadding, left, 6);
        Assert.Equal(width - HomeLayoutPlan.PagePadding, right, 6);
    }

    [Fact]
    public void Column_bounds_of_one_column_layout_have_no_gap()
    {
        var plan = PlanFor(390, 844);

        var (left, gapStart, gapEnd, right) = plan.ColumnBounds(390);

        Assert.Equal(HomeLayoutPlan.PagePadding, left, 6);
        Assert.Equal(390 - HomeLayoutPlan.PagePadding, right, 6);
        Assert.Equal(gapStart, gapEnd);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(768, 1024)]
    [InlineData(1024, 768)]
    [InlineData(1400, 900)]
    public void Record_buttons_are_stacked_vertically_unless_short_landscape(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.False(plan.RecordButtonsHorizontal);
        Assert.Equal(HomeLayoutPlan.DoneCharacterWidthNormal, plan.DoneCharacterWidth);
    }

    [Theory]
    [InlineData(568, 320)] // iPhone SE（第1世代）横
    [InlineData(667, 375)] // iPhone SE 横（Medium）
    [InlineData(844, 390)] // iPhone 横（Expanded）
    [InlineData(932, 430)] // iPhone Pro Max 横
    public void Short_landscape_puts_record_buttons_side_by_side_with_smaller_character(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.True(plan.RecordButtonsHorizontal);
        Assert.True(plan.DoneCharacterWidth < HomeLayoutPlan.DoneCharacterWidthNormal);
        Assert.True(plan.DoneCharacterWidth >= 120);
    }

    [Fact]
    public void Normal_done_character_width_matches_pwa_size()
    {
        Assert.Equal(200, HomeLayoutPlan.DoneCharacterWidthNormal);
    }

    [Fact]
    public void Same_layout_gives_equal_plan_so_page_can_skip_relayout()
    {
        Assert.Equal(PlanFor(390, 844), PlanFor(400, 800));
        Assert.NotEqual(PlanFor(390, 844), PlanFor(844, 390));
        Assert.NotEqual(PlanFor(599, 900), PlanFor(600, 900));
        // Medium と Expanded はホームでは同じ2列（2026-11-29 の改訂）なので組み直さない
        Assert.Equal(PlanFor(839, 900), PlanFor(840, 900));
    }

    [Fact]
    public void Unknown_size_before_layout_falls_back_to_compact_vertical()
    {
        var plan = PlanFor(-1, -1);

        Assert.Equal(1, plan.ColumnCount);
        Assert.False(plan.RecordButtonsHorizontal);
    }
    [Fact]
    public void First_layout_does_not_scroll()
    {
        Assert.False(HomeLayoutPlan.ShouldScrollToTop(null, PlanFor(390, 844)));
        Assert.False(HomeLayoutPlan.ShouldScrollToTop(null, PlanFor(951, 669)));
    }

    [Theory]
    [InlineData(466, 678, 951, 669)]  // iPhone Duo: 外画面 → 開く
    [InlineData(951, 669, 466, 678)]  // 閉じる
    [InlineData(412, 915, 700, 1000)] // Galaxy Z Fold: 閉じた → 開いた
    public void Changing_the_column_count_scrolls_back_to_top(double w1, double h1, double w2, double h2)
    {
        // 1列↔2列で区画の並びが変わると、前のスクロール位置のままでは右の列のタブなどが上に隠れるので先頭に戻す
        Assert.True(HomeLayoutPlan.ShouldScrollToTop(PlanFor(w1, h1), PlanFor(w2, h2)));
    }

    [Theory]
    [InlineData(360, 780, 390, 700)]   // 1列のまま大きさが変わる（分割表示など）
    [InlineData(390, 844, 400, 844)]   // 1列のまま幅だけ少し変わる
    [InlineData(700, 1000, 1000, 700)] // 2列のまま回転
    [InlineData(951, 669, 951, 669)]   // 変わらない
    public void Same_column_count_keeps_scroll_position(double w1, double h1, double w2, double h2)
    {
        Assert.False(HomeLayoutPlan.ShouldScrollToTop(PlanFor(w1, h1), PlanFor(w2, h2)));
    }
}
