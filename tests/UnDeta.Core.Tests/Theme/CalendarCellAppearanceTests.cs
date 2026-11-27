using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// カレンダーのマスの見た目（PWA 版 styles.css の .cal-day と同じ）:
/// 「出た」は濃い塗り、「ちょっと出た」は薄い塗り＋2px の枠（色だけに頼らない）、未記録は控えめな塗り、
/// 未来の日は塗りなし・薄い文字、今日は文字色の 2px の外枠。
/// </summary>
public sealed class CalendarCellAppearanceTests
{
    [Fact]
    public void Done_is_filled_with_accent_and_bold()
    {
        var a = CalendarCellAppearance.For(RecordStatus.Done, isToday: false, isEnabled: true);

        Assert.Same(AppPalette.Accent, a.Background);
        Assert.Same(AppPalette.AccentText, a.Text);
        Assert.Null(a.Border);
        Assert.Equal(0, a.BorderWidth);
        Assert.True(a.IsBold);
        Assert.Equal(1.0, a.Opacity);
        Assert.Null(a.Outline);
    }

    [Fact]
    public void Little_is_light_fill_with_accent_border()
    {
        var a = CalendarCellAppearance.For(RecordStatus.Little, isToday: false, isEnabled: true);

        Assert.Same(AppPalette.LittleBg, a.Background);
        Assert.Same(AppPalette.LittleText, a.Text);
        Assert.Same(AppPalette.Accent, a.Border);
        Assert.Equal(2, a.BorderWidth);
        Assert.True(a.IsBold);
    }

    [Fact]
    public void Not_recorded_is_secondary()
    {
        var a = CalendarCellAppearance.For(RecordStatus.None, isToday: false, isEnabled: true);

        Assert.Same(AppPalette.Secondary, a.Background);
        Assert.Same(AppPalette.SecondaryText, a.Text);
        Assert.Null(a.Border);
        Assert.False(a.IsBold);
        Assert.Equal(1.0, a.Opacity);
    }

    [Fact]
    public void Future_is_transparent_and_muted()
    {
        var a = CalendarCellAppearance.For(RecordStatus.None, isToday: false, isEnabled: false);

        Assert.Null(a.Background);
        Assert.Same(AppPalette.TextMuted, a.Text);
        Assert.Null(a.Border);
        Assert.False(a.IsBold);
        Assert.Equal(0.6, a.Opacity);
    }

    [Fact]
    public void Future_records_are_not_shown_as_recorded()
    {
        // 未来の日に記録があっても（時計を戻した場合など）押せない見た目にする（PWA 版の :disabled が勝つ）
        var a = CalendarCellAppearance.For(RecordStatus.Done, isToday: false, isEnabled: false);

        Assert.Null(a.Background);
        Assert.Same(AppPalette.TextMuted, a.Text);
    }

    [Theory]
    [InlineData(RecordStatus.None)]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Today_has_text_colored_outline(RecordStatus status)
    {
        var a = CalendarCellAppearance.For(status, isToday: true, isEnabled: true);

        Assert.Same(AppPalette.Text, a.Outline);
        Assert.Equal(2, CalendarCellAppearance.OutlineWidth);
    }

    [Fact]
    public void Corner_radius_and_minimum_size_follow_pwa_and_touch_targets()
    {
        Assert.Equal(10, CalendarCellAppearance.CornerRadius);
        // 2.9rem ≒ 46px。iOS 44pt / Android 48dp 以上にする
        Assert.True(CalendarCellAppearance.MinimumHeight >= 48);
        Assert.Equal(4, CalendarCellAppearance.Gap);
    }
}
