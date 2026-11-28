using System.Globalization;
using UnDeta.Core.Layout;
using UnDeta.Core.Records;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 説明文の「ⓘ」の吹き出し（SPEC「機能」4 のまとめて記録の説明、5 の「これまでの記録」の説明）。
/// ⓘ をタップすると開き、もう一度タップするか外側をタップすると閉じる。開いたら説明を読み上げる。
/// 吹き出しは ⓘ の下に重ねて出し、欄の幅からはみ出さない。
/// </summary>
public sealed class InfoBubbleTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public InfoBubbleTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    // ---- 開閉 ----

    [Fact]
    public void Starts_closed_and_keeps_text_and_button_description()
    {
        var bubble = new InfoBubbleViewModel("text", "about-this");

        Assert.False(bubble.IsOpen);
        Assert.Equal("text", bubble.Text);
        Assert.Equal("about-this", bubble.ButtonDescription);
    }

    [Fact]
    public void Toggle_opens_then_closes()
    {
        var bubble = new InfoBubbleViewModel("text", "about-this");

        bubble.ToggleCommand.Execute(null);
        Assert.True(bubble.IsOpen);

        bubble.ToggleCommand.Execute(null);
        Assert.False(bubble.IsOpen);
    }

    [Fact]
    public void Close_closes_and_is_harmless_when_already_closed()
    {
        var bubble = new InfoBubbleViewModel("text", "about-this");
        var changes = 0;
        bubble.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(InfoBubbleViewModel.IsOpen) ? 1 : 0;

        bubble.Close();
        Assert.Equal(0, changes);

        bubble.Open();
        bubble.Close();
        Assert.False(bubble.IsOpen);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Opening_raises_opened_with_text_to_announce_only_once()
    {
        var bubble = new InfoBubbleViewModel("text", "about-this");
        var announced = new List<string>();
        bubble.Opened += (_, text) => announced.Add(text);

        bubble.Open();
        bubble.Open(); // 開いているときにもう一度開いても読み上げない
        bubble.Close();

        Assert.Equal(["text"], announced);
    }

    [Fact]
    public void Available_by_default_and_closes_when_made_unavailable()
    {
        var bubble = new InfoBubbleViewModel("text", "about-this");
        Assert.True(bubble.IsAvailable);
        bubble.Open();

        bubble.IsAvailable = false;

        Assert.False(bubble.IsOpen);
        bubble.ToggleCommand.Execute(null); // 出ていない ⓘ では開かない
        Assert.False(bubble.IsOpen);
    }

    [Fact]
    public void Constructor_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new InfoBubbleViewModel(null!, "d"));
        Assert.Throws<ArgumentNullException>(() => new InfoBubbleViewModel("t", null!));
    }

    // ---- 同時に開くのは1つだけ・外側のタップ ----

    [Fact]
    public void Group_keeps_only_one_bubble_open()
    {
        var a = new InfoBubbleViewModel("a", "d");
        var b = new InfoBubbleViewModel("b", "d");
        using var group = new InfoBubbleGroup(a, b);

        a.Open();
        b.Open();

        Assert.False(a.IsOpen);
        Assert.True(b.IsOpen);
        Assert.True(group.AnyOpen);
    }

    [Fact]
    public void Group_close_all_is_the_outside_tap()
    {
        var a = new InfoBubbleViewModel("a", "d");
        var b = new InfoBubbleViewModel("b", "d");
        using var group = new InfoBubbleGroup(a, b);
        a.Open();

        group.CloseAll();

        Assert.False(a.IsOpen);
        Assert.False(b.IsOpen);
        Assert.False(group.AnyOpen);
    }

    [Fact]
    public void Disposed_group_no_longer_closes_others()
    {
        var a = new InfoBubbleViewModel("a", "d");
        var b = new InfoBubbleViewModel("b", "d");
        var group = new InfoBubbleGroup(a, b);
        group.Dispose();

        a.Open();
        b.Open();

        Assert.True(a.IsOpen);
        Assert.True(b.IsOpen);
    }

    // ---- カレンダー（まとめて記録の説明）・ヒートマップの説明 ----

    private (CalendarViewModel Calendar, CalendarLabels Labels) CreateCalendar()
    {
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var labels = new CalendarLabels(calendar, CalendarLabelsTests.Texts);
        calendar.Refresh();
        return (calendar, labels);
    }

    [Fact]
    public void Calendar_bulk_info_explains_bulk_mode()
    {
        var (_, labels) = CreateCalendar();

        Assert.Equal("bulk-instruction", labels.BulkInfo.Text);
        Assert.Equal("info-button", labels.BulkInfo.ButtonDescription);
        Assert.False(labels.BulkInfo.IsOpen);
    }

    [Fact]
    public void Calendar_bulk_info_is_available_only_in_bulk_mode()
    {
        var (calendar, labels) = CreateCalendar();
        Assert.False(labels.BulkInfo.IsAvailable);

        calendar.StartBulkCommand.Execute(null);
        Assert.True(labels.BulkInfo.IsAvailable);

        calendar.FinishBulkCommand.Execute(null);
        Assert.False(labels.BulkInfo.IsAvailable);
    }

    [Fact]
    public void Calendar_bulk_info_closes_when_bulk_mode_ends()
    {
        var (calendar, labels) = CreateCalendar();
        calendar.StartBulkCommand.Execute(null);
        labels.BulkInfo.Open();
        Assert.True(labels.BulkInfo.IsOpen);

        calendar.FinishBulkCommand.Execute(null);

        Assert.False(labels.BulkInfo.IsOpen);
    }

    [Fact]
    public void Heatmap_info_explains_view_only()
    {
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        using var labels = new HeatmapLabels(heatmap, HeatmapLabelsTests.Texts);

        Assert.Equal("hint", labels.Info.Text);
        Assert.Equal("info-button", labels.Info.ButtonDescription);
    }

    [Fact]
    public void Info_button_description_is_localized()
    {
        var ja = new CultureInfo("ja-JP");
        var en = new CultureInfo("en-US");

        Assert.Equal("説明", LocalizedTexts.CalendarView(ja).InfoButton);
        Assert.Equal("About this", LocalizedTexts.CalendarView(en).InfoButton);
        Assert.Equal("説明", LocalizedTexts.HeatmapSection(ja).InfoButton);
        Assert.Equal("About this", LocalizedTexts.HeatmapSection(en).InfoButton);
    }

    // ---- 吹き出しの位置（欄の幅からはみ出さない、矢印は ⓘ の真下） ----

    [Fact]
    public void Placement_starts_under_the_icon_and_fits_the_preferred_width()
    {
        // 幅 400 の欄、ⓘ の中心が x=150
        var p = InfoBubblePlacement.For(containerWidth: 400, anchorCenterX: 150);

        Assert.Equal(InfoBubblePlacement.MaxWidth, p.Width);
        Assert.True(p.Left >= 0);
        Assert.True(p.Left + p.Width <= 400);
        // 矢印の中心は ⓘ の中心
        Assert.Equal(150, p.Left + p.ArrowLeft + (InfoBubblePlacement.ArrowSize / 2), 3);
    }

    [Theory]
    [InlineData(300, 280)] // 右端近く
    [InlineData(300, 5)] // 左端近く
    [InlineData(200, 100)] // 欄が吹き出しの最大幅より狭い
    [InlineData(1000, 990)]
    public void Placement_stays_inside_the_container(double width, double anchor)
    {
        var p = InfoBubblePlacement.For(width, anchor);

        Assert.True(p.Left >= 0, $"left {p.Left}");
        Assert.True(p.Left + p.Width <= width + 0.001, $"right {p.Left + p.Width}");
        Assert.True(p.Width <= InfoBubblePlacement.MaxWidth);
        // 矢印は吹き出しの角丸の内側
        Assert.True(p.ArrowLeft >= InfoBubblePlacement.CornerRadius);
        Assert.True(p.ArrowLeft + InfoBubblePlacement.ArrowSize <= p.Width - InfoBubblePlacement.CornerRadius + 0.001);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(double.NaN, 10)]
    [InlineData(300, double.NaN)]
    public void Placement_of_unmeasured_values_does_not_throw(double width, double anchor)
    {
        var p = InfoBubblePlacement.For(width, anchor);

        Assert.True(p.Width >= 0);
        Assert.True(double.IsFinite(p.Left) && double.IsFinite(p.ArrowLeft));
    }
}
