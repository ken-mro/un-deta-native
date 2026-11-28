using System.Text.RegularExpressions;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 実行中のサイズ変化（回転・開閉・分割表示）に、アプリを再起動せず状態を保ったまま追従すること（SPEC「折りたたみ端末・大画面・回転」）。
/// App（MAUI）は Core のテストから参照できないので、C# をファイルとして読んで確かめる。判断の中身は
/// <see cref="Theme.HeatmapScrollAnchorTests"/>・<see cref="HomeLayoutPlanTests"/> で検査する。
/// </summary>
public sealed partial class SizeChangeStateTests
{
    private const string HeatmapCode = "src/UnDeta.App/Controls/HeatmapView.xaml.cs";
    private const string CalendarCode = "src/UnDeta.App/Controls/CalendarView.xaml.cs";
    private const string ProgramCode = "src/UnDeta.App/MauiProgram.cs";
    private const string ActivityCode = "src/UnDeta.App/Platforms/Android/MainActivity.cs";

    [GeneratedRegex(@"ConfigurationChanges\s*=\s*([^,\]\)]+)")]
    private static partial Regex ConfigurationChanges();

    [Fact]
    public void Heatmap_keeps_scroll_position_through_size_changes()
    {
        var code = RepoFiles.ReadText(HeatmapCode);

        Assert.Contains("HeatmapScrollAnchor _scrollAnchor", code, StringComparison.Ordinal);
        Assert.Contains("GridScroll.SizeChanged", code, StringComparison.Ordinal);
        Assert.Contains("GridScroll.Scrolled", code, StringComparison.Ordinal);
        Assert.Contains("_scrollAnchor.Arrange(", code, StringComparison.Ordinal);
        Assert.Contains("_scrollAnchor.Scrolled(", code, StringComparison.Ordinal);
        // 「最初の1回だけ最新の週へ」のフラグは、幅が変わったときにずらし直せないので使わない
        Assert.DoesNotContain("_scrollPending", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Calendar_refits_weekday_headers_when_width_changes()
    {
        var code = RepoFiles.ReadText(CalendarCode);

        Assert.Contains("WeekdayGrid.SizeChanged", code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("HomeViewModel")]
    [InlineData("HomeLabels")]
    [InlineData("CalendarViewModel")]
    [InlineData("CalendarLabels")]
    [InlineData("HeatmapViewModel")]
    [InlineData("HeatmapLabels")]
    [InlineData("BackupViewModel")]
    [InlineData("BackupLabels")]
    [InlineData("HomeTabsViewModel")]
    public void Screen_state_lives_in_singletons(string type)
    {
        // 表示中の月・今日の状態・ヒートマップ・バックアップの状態は ViewModel が持つので、ページが作り直されても失われない
        var code = RepoFiles.ReadText(ProgramCode);

        Assert.Matches(new Regex($@"AddSingleton(<{type}>\(|\(sp => new {type}\()"), code);
    }

    [Theory]
    [InlineData("ScreenSize")]
    [InlineData("Orientation")]
    [InlineData("ScreenLayout")]
    [InlineData("SmallestScreenSize")]
    public void Android_activity_is_not_recreated_on_size_change(string change)
    {
        // 回転・開閉・分割表示で Activity を作り直さず、MAUI の SizeChanged で組み直す
        var match = ConfigurationChanges().Match(RepoFiles.ReadText(ActivityCode));

        Assert.True(match.Success, "MainActivity に ConfigurationChanges がありません");
        Assert.Contains($"ConfigChanges.{change}", match.Groups[1].Value.Split('|').Select(s => s.Trim()));
    }
}
