namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 日付を指定した記録シートの画面側（SPEC「機能」4）。判断は <c>DayRecordSheetViewModel</c>（Core）にあり、
/// 画面はホームと同じキャラクターボタン・強調の枠・演出の部品を使って薄く保つ。App は Core のテストから参照できないので、ファイルとして読んで確かめる。
/// </summary>
public sealed class DayRecordSheetXamlTests
{
    private const string SheetXaml = "src/UnDeta.App/DayRecordSheetPage.xaml";
    private const string SheetCode = "src/UnDeta.App/DayRecordSheetPage.xaml.cs";
    private const string ServiceCode = "src/UnDeta.App/Services/MauiDaySheetService.cs";
    private const string CelebrationXaml = "src/UnDeta.App/Controls/CelebrationView.xaml";
    private const string CalendarCode = "src/UnDeta.App/Controls/CalendarView.xaml.cs";

    [Fact]
    public void Sheet_uses_the_same_character_buttons_as_home()
    {
        var xaml = RepoFiles.ReadText(SheetXaml);

        Assert.Contains("PooCharacter.Large", xaml, StringComparison.Ordinal);
        Assert.Contains("PooCharacter.Mini", xaml, StringComparison.Ordinal);
        Assert.Contains("ChooseDoneCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("ChooseLittleCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("HomeLayoutPlan.DoneCharacterWidthShort", xaml, StringComparison.Ordinal);

        // 押している間は少し縮む（ホームと同じ）
        var code = RepoFiles.ReadText(SheetCode);
        Assert.Contains("SetPressed(true)", code, StringComparison.Ordinal);
        Assert.Contains("SetPressed(false)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Sheet_emphasises_the_recorded_status_with_the_home_outline()
    {
        var xaml = RepoFiles.ReadText(SheetXaml);

        Assert.Contains("Binding IsDoneCurrent", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding IsLittleCurrent", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding DoneDescription", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding LittleDescription", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Sheet_has_clear_only_when_recorded_and_cancel()
    {
        var xaml = RepoFiles.ReadText(SheetXaml);

        Assert.Contains("ClearCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding CanClear}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("CancelCommand", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Sheet_celebrates_with_the_shared_celebration_view_then_closes()
    {
        Assert.True(File.Exists(RepoFiles.PathOf(CelebrationXaml)));
        Assert.Contains("controls:CelebrationView", RepoFiles.ReadText(SheetXaml), StringComparison.Ordinal);
        Assert.Contains("controls:CelebrationView", RepoFiles.ReadText("src/UnDeta.App/MainPage.xaml"), StringComparison.Ordinal);

        var code = RepoFiles.ReadText(SheetCode);
        Assert.Contains("CelebrationShown", code, StringComparison.Ordinal);
        Assert.Contains("CloseDelay", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Dismissing_the_sheet_cancels_it()
    {
        var code = RepoFiles.ReadText(SheetCode);

        Assert.Contains("OnBackButtonPressed", code, StringComparison.Ordinal);
        Assert.Contains(".Cancel()", code, StringComparison.Ordinal);
        Assert.Contains("TapGestureRecognizer", RepoFiles.ReadText(SheetXaml), StringComparison.Ordinal);
    }

    [Fact]
    public void Service_is_registered_and_shows_a_modal()
    {
        Assert.Contains("IDaySheetService, MauiDaySheetService", RepoFiles.ReadText("src/UnDeta.App/MauiProgram.cs"), StringComparison.Ordinal);
        Assert.Contains("PushModalAsync", RepoFiles.ReadText(ServiceCode), StringComparison.Ordinal);
    }

    [Fact]
    public void Calendar_cell_bounces_after_the_sheet_closes_unless_reduce_motion()
    {
        var code = RepoFiles.ReadText(CalendarCode);

        Assert.Contains("DayBumped", code, StringComparison.Ordinal);
        Assert.Contains("IsReduceMotionEnabled", code, StringComparison.Ordinal);
    }
}
