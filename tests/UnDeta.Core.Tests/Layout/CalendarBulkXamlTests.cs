using System.Xml.Linq;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 「まとめて記録」の画面（App）。判断は Core（CalendarViewModel・CalendarLabels）にあり、画面は
/// ボタンをコマンドにつなぐことと、なぞる指の位置を Core に渡すこと、なぞる間はページのスクロールを止めることだけをする。
/// App は Core のテストから参照できないので、XAML・C# をファイルとして読んで確かめる。
/// </summary>
public sealed class CalendarBulkXamlTests
{
    private const string CalendarViewXaml = "src/UnDeta.App/Controls/CalendarView.xaml";
    private const string CalendarViewCode = "src/UnDeta.App/Controls/CalendarView.xaml.cs";
    private const string PaintSurfaceCode = "src/UnDeta.App/Controls/CalendarPaintSurface.cs";
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    private static List<XElement> Buttons() =>
        XDocument.Load(RepoFiles.PathOf(CalendarViewXaml)).Descendants(Maui + "Button").ToList();

    private static XElement ButtonFor(string command) =>
        Buttons().Single(b => (string?)b.Attribute("Command") == $"{{Binding Calendar.{command}}}");

    [Theory]
    [InlineData("StartBulkCommand", "{Binding Texts.BulkStart}")]
    [InlineData("FinishBulkCommand", "{Binding Texts.BulkFinish}")]
    [InlineData("ChooseBulkDoneCommand", "{Binding Texts.BulkDone}")]
    [InlineData("ChooseBulkLittleCommand", "{Binding Texts.BulkLittle}")]
    public void Bulk_buttons_are_bound_to_the_view_model(string command, string text)
    {
        var button = ButtonFor(command);

        Assert.Equal(text, (string?)button.Attribute("Text"));
        Assert.Equal(text, (string?)button.Attribute("SemanticProperties.Description"));
    }

    [Fact]
    public void Start_button_shows_only_outside_the_mode()
    {
        Assert.Equal("{Binding Calendar.IsNotBulkMode}", (string?)ButtonFor("StartBulkCommand").Attribute("IsVisible"));
    }

    [Theory]
    [InlineData("ChooseBulkDoneCommand", "{Binding BulkDoneHint}")]
    [InlineData("ChooseBulkLittleCommand", "{Binding BulkLittleHint}")]
    public void Kind_buttons_tell_screen_readers_which_is_selected(string command, string hint)
    {
        Assert.Equal(hint, (string?)ButtonFor(command).Attribute("SemanticProperties.Hint"));
    }

    [Theory]
    [InlineData("ChooseBulkDoneCommand", "Calendar.IsBulkDone")]
    [InlineData("ChooseBulkLittleCommand", "Calendar.IsBulkLittle")]
    public void Selected_kind_is_highlighted(string command, string binding)
    {
        var triggers = ButtonFor(command).Descendants(Maui + "DataTrigger").ToList();

        Assert.Contains(triggers, t => ((string?)t.Attribute("Binding"))?.Contains(binding, StringComparison.Ordinal) == true
                                       && (string?)t.Attribute("Value") == "True");
    }

    [Fact]
    public void Paint_surface_covers_the_day_grid_only_in_bulk_mode_and_is_hidden_from_screen_readers()
    {
        var xaml = RepoFiles.ReadText(CalendarViewXaml);
        var doc = XDocument.Load(RepoFiles.PathOf(CalendarViewXaml));
        var surface = doc.Descendants().Single(e => e.Name.LocalName == "CalendarPaintSurface");

        Assert.Equal("{Binding Calendar.IsBulkMode}", (string?)surface.Attribute("IsVisible"));
        Assert.Equal("False", (string?)surface.Attribute("AutomationProperties.IsInAccessibleTree"));
        // マスのグリッドと同じ親に重ねる（座標がマスのグリッドと一致する）
        Assert.Contains(surface.Parent!.Elements(), e => (string?)e.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")) == "DayGrid");
        Assert.Contains("Calendar.IsBulkMode", xaml);
        // 使い方は常には出さず、ⓘ の吹き出し（BulkInfo）で出す（SPEC 4 の改訂）
        Assert.Contains("BulkInfo", xaml);
    }

    [Fact]
    public void Calendar_view_passes_strokes_to_core()
    {
        var code = RepoFiles.ReadText(CalendarViewCode);

        Assert.Contains(".CellAt(", code);
        Assert.Contains("BeginBulkStroke(", code);
        Assert.Contains("ContinueBulkStroke(", code);
        Assert.Contains("EndBulkStroke(", code);
        Assert.Contains("SemanticProperties.SetHint(", code);
        Assert.Contains("SemanticScreenReader.Announce(", code);
    }

    [Fact]
    public void Paint_surface_stops_the_page_from_scrolling_while_dragging()
    {
        var code = RepoFiles.ReadText(PaintSurfaceCode);

        // Android: 親（ページの ScrollView）にタッチを横取りさせない
        Assert.Contains("RequestDisallowInterceptTouchEvent(true)", code);
        Assert.Contains("RequestDisallowInterceptTouchEvent(false)", code);
        // iOS: 触れた時点で認識するジェスチャーで、ScrollView のパンより先に取る
        Assert.Contains("UIGestureRecognizer", code);
        Assert.Contains("UIGestureRecognizerState.Began", code);
    }

    [Fact]
    public void Paint_surface_does_no_hit_testing_itself()
    {
        // マスを引く判断は Core（CalendarLabels.CellAt）。ここは座標を渡すだけ
        var code = RepoFiles.ReadText(PaintSurfaceCode);

        Assert.DoesNotContain("CellAt", code);
        Assert.DoesNotContain("RecordStatus", code);
    }

    [Fact]
    public void Bulk_controls_move_finish_to_second_row_when_narrow()
    {
        // 狭いカードでは「ちょっと出た」が折り返さないよう、完了を2行目に回す（判断は Core の BulkControlsFit）
        var finish = ButtonFor("FinishBulkCommand");
        Assert.Equal("BulkControlsGrid", (string?)finish.Parent!.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")));
        Assert.Equal("BulkFinishButton", (string?)finish.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2009/xaml")));

        var code = RepoFiles.ReadText(CalendarViewCode);
        Assert.Contains("BulkControlsFit.FinishOnSecondRow(", code);
    }
}
