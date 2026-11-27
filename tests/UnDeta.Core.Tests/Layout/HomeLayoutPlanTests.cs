using UnDeta.Core.Layout;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// ホームの組み方（SPEC「折りたたみ端末・大画面・回転」）: AdaptiveLayout から、
/// 3つの区画（左＝今日・ボタン・N日 / 右＝カレンダー・ヒートマップ / 下＝バックアップ・このアプリについての導線）の
/// Grid 上の位置、内容の最大幅、列のすき間、記録ボタンの並べ方を決める。画面（MainPage）はこれをそのまま当てるだけ。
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
    }

    [Theory]
    [InlineData(600, 900)]
    [InlineData(768, 1024)]
    [InlineData(839, 900)]
    public void Medium_is_one_column_centered_with_560_content(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.Equal(1, plan.ColumnCount);
        Assert.Equal(0, plan.ColumnGap);
        Assert.Equal(HomeLayoutPlan.PageMaxWidth, plan.MaxWidth);
        Assert.Equal(560, plan.MaxWidth - (2 * HomeLayoutPlan.PagePadding));
        Assert.Equal(new GridPlacement(0, 0, 1), plan.Primary);
        Assert.Equal(new GridPlacement(1, 0, 1), plan.Secondary);
        Assert.Equal(new GridPlacement(2, 0, 1), plan.Footer);
    }

    [Theory]
    [InlineData(840, 900)]
    [InlineData(1024, 1366)]
    [InlineData(1400, 900)]
    public void Expanded_is_two_equal_columns_with_gap_and_footer_spanning_both(double width, double height)
    {
        var plan = PlanFor(width, height);

        Assert.Equal(2, plan.ColumnCount);
        Assert.True(plan.ColumnGap >= 24);
        Assert.Equal(double.PositiveInfinity, plan.MaxWidth);
        Assert.Equal(new GridPlacement(0, 0, 1), plan.Primary);
        Assert.Equal(new GridPlacement(0, 1, 1), plan.Secondary);
        Assert.Equal(new GridPlacement(1, 0, 2), plan.Footer);
    }

    [Theory]
    [InlineData(840)]
    [InlineData(841)]
    [InlineData(1024)]
    [InlineData(1400)]
    public void Expanded_columns_are_equal_and_window_center_falls_in_the_gap(double width)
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

    [Fact]
    public void Medium_column_bounds_are_centered_at_560()
    {
        var plan = PlanFor(768, 1024);

        var (left, _, _, right) = plan.ColumnBounds(768);

        Assert.Equal(560, right - left, 6);
        Assert.Equal(768 - right, left, 6);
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
        Assert.NotEqual(PlanFor(839, 900), PlanFor(840, 900));
    }

    [Fact]
    public void Unknown_size_before_layout_falls_back_to_compact_vertical()
    {
        var plan = PlanFor(-1, -1);

        Assert.Equal(1, plan.ColumnCount);
        Assert.False(plan.RecordButtonsHorizontal);
    }
}
