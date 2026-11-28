using UnDeta.Core.Characters;
using UnDeta.Core.Layout;
using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.Tests.Theme;

/// <summary>
/// カレンダーのマスのキャラクター（オーナー承認済みの SPEC 追記、文案は HUMAN_TODO.md）:
/// 記録がある日は日付の数字の下にホームと同じキャラクターを小さく出す。「出た」は大きめ（ホームの「出た」のキャラクター）、
/// 「ちょっと出た」は小さめ（ホームの「ちょっと出た」のキャラクター）。塗り分けは残し、マスの外枠・押せる範囲は変えない。
/// </summary>
public sealed class CalendarCellIconTests
{
    private const string CalendarViewCode = "src/UnDeta.App/Controls/CalendarView.xaml.cs";

    [Fact]
    public void Not_recorded_days_have_no_icon()
    {
        Assert.Null(CalendarCellIcon.For(RecordStatus.None, isEnabled: true));
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    [InlineData(RecordStatus.None)]
    public void Future_days_have_no_icon(RecordStatus status)
    {
        Assert.Null(CalendarCellIcon.For(status, isEnabled: false));
    }

    [Fact]
    public void Done_uses_the_large_home_character()
    {
        var icon = CalendarCellIcon.For(RecordStatus.Done, isEnabled: true)!;

        Assert.Same(PooCharacter.Large, icon.Character);
        Assert.Equal(CalendarCellIcon.DoneHeight, icon.Height);
    }

    [Fact]
    public void Little_uses_the_mini_home_character()
    {
        var icon = CalendarCellIcon.For(RecordStatus.Little, isEnabled: true)!;

        Assert.Same(PooCharacter.Mini, icon.Character);
        Assert.Equal(CalendarCellIcon.LittleHeight, icon.Height);
    }

    [Fact]
    public void Done_is_larger_than_little()
    {
        var done = CalendarCellIcon.For(RecordStatus.Done, isEnabled: true)!;
        var little = CalendarCellIcon.For(RecordStatus.Little, isEnabled: true)!;

        Assert.True(done.Height > little.Height);
        Assert.True(done.Height * done.Width > little.Height * little.Width);
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Width_keeps_the_character_aspect_ratio(RecordStatus status)
    {
        var icon = CalendarCellIcon.For(status, isEnabled: true)!;

        Assert.Equal(icon.Character.ViewBox.AspectRatio, icon.Height / icon.Width, 6);
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Icon_is_small_enough_to_fit_inside_the_cell_on_narrow_phones(RecordStatus status)
    {
        var icon = CalendarCellIcon.For(status, isEnabled: true)!;

        // 幅 320 の端末でも、見た目のマス（押せる幅から両側の余白を引いた幅）に収まる
        var visualWidth = CalendarTapTarget.TapWidth(320) - 2 * (CalendarTapTarget.VisualInset + CalendarTapTarget.OutlineInset);
        Assert.True(icon.Width < visualWidth, $"{icon.Width} < {visualWidth}");
    }

    [Fact]
    public void Number_and_icon_fit_in_the_unchanged_tap_height()
    {
        // 押せる高さ（58）は変えない。上の余白 + 数字の1行（16 の 1.25 倍） + アイコンのぶん がその中に収まる
        var topInset = CalendarTapTarget.VisualInset + CalendarTapTarget.OutlineInset;
        var numberLine = 16 * 1.25;
        Assert.True(topInset + numberLine + CalendarCellIcon.ReservedHeight <= CalendarTapTarget.TapHeight);
        Assert.Equal(58, CalendarTapTarget.TapHeight);
    }

    [Fact]
    public void Reserved_height_covers_the_larger_icon_and_its_bottom_inset()
    {
        Assert.Equal(CalendarCellIcon.DoneHeight + CalendarCellIcon.BottomInset, CalendarCellIcon.ReservedHeight);
        Assert.True(CalendarCellIcon.BottomInset >= CalendarTapTarget.VisualInset + CalendarTapTarget.OutlineInset);
    }

    [Fact]
    public void Done_icon_is_inverted_so_it_shows_on_the_accent_fill()
    {
        var icon = CalendarCellIcon.For(RecordStatus.Done, isEnabled: true)!;

        Assert.Same(AppPalette.AccentText, icon.Body);
        Assert.Same(AppPalette.Accent, icon.Face);
    }

    [Fact]
    public void Little_icon_uses_the_home_colors()
    {
        var icon = CalendarCellIcon.For(RecordStatus.Little, isEnabled: true)!;

        Assert.Same(AppPalette.Accent, icon.Body);
        Assert.Same(AppPalette.AccentText, icon.Face);
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Icon_stands_out_from_the_cell_fill_in_both_themes(RecordStatus status)
    {
        var icon = CalendarCellIcon.For(status, isEnabled: true)!;
        var fill = CalendarCellAppearance.For(status, isToday: false, isEnabled: true).Background!;

        Assert.True(ColorContrast.Ratio(icon.Body.Light, fill.Light) >= 3.0, $"{status} light");
        Assert.True(ColorContrast.Ratio(icon.Body.Dark, fill.Dark) >= 3.0, $"{status} dark");
        Assert.True(ColorContrast.Ratio(icon.Face.Light, icon.Body.Light) >= 3.0, $"{status} face light");
        Assert.True(ColorContrast.Ratio(icon.Face.Dark, icon.Body.Dark) >= 3.0, $"{status} face dark");
    }

    [Fact]
    public void Calendar_view_draws_the_icon_from_core_without_input_or_accessibility()
    {
        var code = RepoFiles.ReadText(CalendarViewCode);

        Assert.Contains("CalendarCellIcon.For(", code);
        Assert.Contains("new PooView", code);
        Assert.Contains("CalendarCellIcon.ReservedHeight", code);
        Assert.Contains("CalendarCellIcon.BottomInset", code);
        // 押せる範囲（ボタン）の高さは変えない
        Assert.Contains("MinimumHeightRequest = CalendarTapTarget.TapHeight", code);
    }

    [Fact]
    public void Poo_view_is_input_transparent_and_hidden_from_screen_readers()
    {
        var code = RepoFiles.ReadText("src/UnDeta.App/Controls/PooView.cs");

        Assert.Contains("InputTransparent = true", code);
        Assert.Contains("AutomationProperties.SetIsInAccessibleTree(this, false)", code);
    }
}
