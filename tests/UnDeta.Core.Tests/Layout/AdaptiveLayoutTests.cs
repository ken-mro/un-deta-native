using UnDeta.Core.Layout;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// ウィンドウの幅・高さ（dp / pt）からレイアウトを決める純粋関数。SPEC「折りたたみ端末・大画面・回転」:
/// Compact（幅 &lt; 600）: 1列 / Medium（600 ≤ 幅 &lt; 840）と Expanded（幅 ≥ 840）: 同じ幅の2列で間に 24 以上のすき間
/// （2026-11-29 の改訂で Medium も2列になった） / 高さ &lt; 480 の横向きはボタンを横に並べる。
/// </summary>
public class AdaptiveLayoutTests
{
    [Fact]
    public void Breakpoint_constants_match_spec()
    {
        Assert.Equal(600, AdaptiveLayout.MediumMinWidth);
        Assert.Equal(840, AdaptiveLayout.ExpandedMinWidth);
        Assert.Equal(480, AdaptiveLayout.ShortHeight);
        Assert.Equal(560, AdaptiveLayout.MediumContentMaxWidth);
        Assert.True(AdaptiveLayout.ExpandedColumnGap >= 24);
    }

    [Theory]
    [InlineData(320, LayoutWidthClass.Compact)]
    [InlineData(375, LayoutWidthClass.Compact)]
    [InlineData(599, LayoutWidthClass.Compact)]
    [InlineData(599.99, LayoutWidthClass.Compact)]
    [InlineData(600, LayoutWidthClass.Medium)]
    [InlineData(600.01, LayoutWidthClass.Medium)]
    [InlineData(768, LayoutWidthClass.Medium)]
    [InlineData(839, LayoutWidthClass.Medium)]
    [InlineData(839.99, LayoutWidthClass.Medium)]
    [InlineData(840, LayoutWidthClass.Expanded)]
    [InlineData(1024, LayoutWidthClass.Expanded)]
    [InlineData(1400, LayoutWidthClass.Expanded)]
    [InlineData(2000, LayoutWidthClass.Expanded)]
    public void Width_class_follows_breakpoints(double width, LayoutWidthClass expected)
    {
        Assert.Equal(expected, AdaptiveLayout.For(width, 900).WidthClass);
    }

    [Fact]
    public void Compact_is_single_column_filling_width()
    {
        var l = AdaptiveLayout.For(390, 844);
        Assert.Equal(LayoutWidthClass.Compact, l.WidthClass);
        Assert.Equal(1, l.ColumnCount);
        Assert.False(l.IsTwoColumn);
        Assert.Null(l.ContentMaxWidth);
        Assert.Equal(0, l.ColumnGap);
    }

    [Fact]
    public void Medium_is_two_equal_columns_with_gap()
    {
        var l = AdaptiveLayout.For(700, 1000); // 開いた Galaxy Z Fold 程度
        Assert.Equal(LayoutWidthClass.Medium, l.WidthClass);
        Assert.Equal(2, l.ColumnCount);
        Assert.True(l.IsTwoColumn);
        Assert.Null(l.ContentMaxWidth);
        Assert.Equal(AdaptiveLayout.ExpandedColumnGap, l.ColumnGap);
    }

    [Fact]
    public void Expanded_is_two_equal_columns_with_gap()
    {
        var l = AdaptiveLayout.For(884, 1104); // 開いた折りたたみ端末程度
        Assert.Equal(LayoutWidthClass.Expanded, l.WidthClass);
        Assert.Equal(2, l.ColumnCount);
        Assert.True(l.IsTwoColumn);
        Assert.Null(l.ContentMaxWidth);
        Assert.Equal(AdaptiveLayout.ExpandedColumnGap, l.ColumnGap);
        Assert.True(l.ColumnGap >= 24);
    }

    [Theory]
    [InlineData(844, 390, true)]   // iPhone 横向き
    [InlineData(932, 430, true)]   // 大きい iPhone 横向き
    [InlineData(700, 479, true)]
    [InlineData(700, 479.99, true)]
    [InlineData(700, 480, false)]  // 境界: 480 は低くない
    [InlineData(1024, 768, false)] // iPad 横向き
    [InlineData(390, 844, false)]  // 縦向き
    [InlineData(400, 400, false)]  // 正方形は横向きではない
    [InlineData(300, 450, false)]  // 低いが縦長（横向きではない）
    public void Short_landscape_requires_height_below_480_and_width_above_height(double width, double height, bool expected)
    {
        var l = AdaptiveLayout.For(width, height);
        Assert.Equal(expected, l.IsShortLandscape);
        Assert.Equal(expected, l.ButtonsHorizontal);
    }

    [Fact]
    public void Short_landscape_keeps_width_class()
    {
        Assert.Equal(LayoutWidthClass.Compact, AdaptiveLayout.For(560, 320).WidthClass);
        Assert.Equal(LayoutWidthClass.Medium, AdaptiveLayout.For(740, 360).WidthClass);
        Assert.True(AdaptiveLayout.For(740, 360).IsTwoColumn);
        var phone = AdaptiveLayout.For(932, 430);
        Assert.Equal(LayoutWidthClass.Expanded, phone.WidthClass);
        Assert.True(phone.IsTwoColumn);
        Assert.True(phone.IsShortLandscape);
    }

    [Theory]
    [InlineData(-1, -1)]   // MAUI の Window はレイアウト前に -1 を返す
    [InlineData(0, 0)]
    [InlineData(-1, 800)]
    [InlineData(double.NaN, 800)]
    [InlineData(double.PositiveInfinity, 800)]
    [InlineData(double.NegativeInfinity, 800)]
    public void Unknown_width_falls_back_to_compact(double width, double height)
    {
        var l = AdaptiveLayout.For(width, height);
        Assert.Equal(LayoutWidthClass.Compact, l.WidthClass);
        Assert.Equal(1, l.ColumnCount);
        Assert.False(l.IsShortLandscape);
    }

    [Theory]
    [InlineData(844, -1)]
    [InlineData(844, 0)]
    [InlineData(844, double.NaN)]
    [InlineData(844, double.PositiveInfinity)]
    public void Unknown_height_is_not_short_landscape_but_width_still_applies(double width, double height)
    {
        var l = AdaptiveLayout.For(width, height);
        Assert.Equal(LayoutWidthClass.Expanded, l.WidthClass);
        Assert.False(l.IsShortLandscape);
        Assert.False(l.ButtonsHorizontal);
    }

    [Fact]
    public void Same_input_gives_equal_result_and_change_is_detectable()
    {
        Assert.Equal(AdaptiveLayout.For(390, 844), AdaptiveLayout.For(390, 844));
        Assert.Equal(AdaptiveLayout.For(390, 844), AdaptiveLayout.For(400, 900)); // 同じ判定なら等しい（再描画不要）
        Assert.NotEqual(AdaptiveLayout.For(390, 844), AdaptiveLayout.For(844, 390)); // 回転
        Assert.NotEqual(AdaptiveLayout.For(390, 844), AdaptiveLayout.For(884, 1104)); // 開く
    }
}
