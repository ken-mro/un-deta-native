using System.ComponentModel;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// カレンダー画面に出す文字とマス（SPEC「機能」4）: 見出し「YYYY年M月」とその月の「出た N日（ちょっと M日）」、
/// 日曜始まりの曜日、マスの位置・日の数字・読み上げ・押せるか（未来は押せない）・今日の強調。
/// 文言そのものは App が resx から作って <see cref="CalendarTexts"/> で渡す。
/// </summary>
public sealed class CalendarLabelsTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public CalendarLabelsTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    internal static CalendarTexts Texts { get; } = new()
    {
        SectionTitle = "calendar",
        MonthTitle = (y, m) => $"month:{y}-{m}",
        MonthSummary = (done, little) => $"summary:{done}/{little}",
        PreviousMonth = "prev",
        NextMonth = "next",
        WeekdayHeaders = ["su", "mo", "tu", "we", "th", "fr", "sa"],
        DayDescription = (date, status, isToday) => $"day:{DateKey.ToKey(date)}:{status}:{isToday}",
        StorageError = "storage-error",
        BulkStart = "bulk-start",
        BulkFinish = "bulk-finish",
        BulkInstruction = "bulk-instruction",
        InfoButton = "info-button",
        BulkDone = "done",
        BulkLittle = "little",
        BulkSelected = "selected",
        BulkCellHint = (chosen, current) => $"bulk-hint:{chosen}:{current}",
    };

    private (CalendarViewModel Calendar, CalendarLabels Labels) Create()
    {
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var labels = new CalendarLabels(calendar, Texts);
        calendar.Refresh();
        return (calendar, labels);
    }

    private static List<string> TrackChanges(INotifyPropertyChanged o)
    {
        var names = new List<string>();
        o.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    private static CalendarCell CellOf(CalendarLabels labels, int day) => labels.Cells.Single(c => c.Day.Day == day);

    [Fact]
    public void Constructor_rejects_null()
    {
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        Assert.Throws<ArgumentNullException>(() => new CalendarLabels(null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new CalendarLabels(calendar, null!));
    }

    [Fact]
    public void Exposes_calendar_and_texts_for_binding()
    {
        var (calendar, labels) = Create();

        Assert.Same(calendar, labels.Calendar);
        Assert.Same(Texts, labels.Texts);
        Assert.Equal(["su", "mo", "tu", "we", "th", "fr", "sa"], labels.WeekdayHeaders);
    }

    [Fact]
    public void Month_title_and_summary_of_current_month()
    {
        _repo.Set(new DateOnly(2026, 11, 1), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 2), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 3), RecordStatus.Little);
        _repo.Set(new DateOnly(2026, 10, 3), RecordStatus.Done);

        var (_, labels) = Create();

        Assert.Equal("month:2026-11", labels.MonthTitle);
        Assert.Equal("summary:2/1", labels.MonthSummary);
    }

    [Fact]
    public void Cells_are_placed_sunday_first_with_rows_and_columns()
    {
        // 2026-11-01 は日曜、30日まで → 5行
        var (_, labels) = Create();

        Assert.Equal(30, labels.Cells.Count);
        Assert.Equal(5, labels.RowCount);
        var first = CellOf(labels, 1);
        Assert.Equal((0, 0), (first.Row, first.Column));
        var seventh = CellOf(labels, 7);
        Assert.Equal((0, 6), (seventh.Row, seventh.Column));
        var last = CellOf(labels, 30);
        Assert.Equal((4, 1), (last.Row, last.Column));
        Assert.Equal(Enumerable.Range(1, 30), labels.Cells.Select(c => c.Day.Day));
    }

    [Fact]
    public void Leading_blanks_shift_the_first_day()
    {
        // 2026-10-01 は木曜（列 4）、31日まで → 5行
        var (calendar, labels) = Create();
        calendar.PreviousMonthCommand.Execute(null);

        Assert.Equal("month:2026-10", labels.MonthTitle);
        Assert.Equal((0, 4), (CellOf(labels, 1).Row, CellOf(labels, 1).Column));
        Assert.Equal((4, 6), (CellOf(labels, 31).Row, CellOf(labels, 31).Column));
        Assert.Equal(5, labels.RowCount);
    }

    [Fact]
    public void Cell_text_is_the_day_number_in_ascii_digits()
    {
        var (_, labels) = Create();

        Assert.Equal("1", CellOf(labels, 1).Text);
        Assert.Equal("27", CellOf(labels, 27).Text);
    }

    [Fact]
    public void Cell_description_has_date_status_and_today()
    {
        _repo.Set(new DateOnly(2026, 11, 26), RecordStatus.Little);
        _repo.Set(new DateOnly(2026, 11, 27), RecordStatus.Done);

        var (_, labels) = Create();

        Assert.Equal("day:2026-11-26:Little:False", CellOf(labels, 26).Description);
        Assert.Equal("day:2026-11-27:Done:True", CellOf(labels, 27).Description);
        Assert.Equal("day:2026-11-28:None:False", CellOf(labels, 28).Description);
    }

    [Fact]
    public void Future_cells_are_disabled_and_today_is_marked()
    {
        var (_, labels) = Create();

        Assert.True(CellOf(labels, 26).IsEnabled);
        Assert.True(CellOf(labels, 27).IsEnabled);
        Assert.True(CellOf(labels, 27).IsToday);
        Assert.False(CellOf(labels, 26).IsToday);
        Assert.False(CellOf(labels, 28).IsEnabled);
        Assert.Single(labels.Cells, c => c.IsToday);
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Cell_status_follows_records(RecordStatus status)
    {
        _repo.Set(new DateOnly(2026, 11, 5), status);

        var (_, labels) = Create();

        Assert.Equal(status, CellOf(labels, 5).Status);
        Assert.Equal(RecordStatus.None, CellOf(labels, 6).Status);
    }

    [Fact]
    public void Editing_a_day_updates_cells_and_summary_and_notifies()
    {
        var (calendar, labels) = Create();
        var changes = TrackChanges(labels);

        calendar.SetStatus(new DateOnly(2026, 11, 10), RecordStatus.Done);

        Assert.Equal(RecordStatus.Done, CellOf(labels, 10).Status);
        Assert.Equal("summary:1/0", labels.MonthSummary);
        Assert.Contains(nameof(CalendarLabels.Cells), changes);
        Assert.Contains(nameof(CalendarLabels.MonthSummary), changes);
        Assert.DoesNotContain(nameof(CalendarLabels.MonthTitle), changes);
    }

    [Fact]
    public void Moving_months_updates_title_and_notifies()
    {
        var (calendar, labels) = Create();
        var changes = TrackChanges(labels);

        calendar.PreviousMonthCommand.Execute(null);

        Assert.Equal("month:2026-10", labels.MonthTitle);
        Assert.Contains(nameof(CalendarLabels.MonthTitle), changes);
        Assert.Contains(nameof(CalendarLabels.Cells), changes);
        Assert.All(labels.Cells, c => Assert.True(c.IsEnabled));
        Assert.DoesNotContain(labels.Cells, c => c.IsToday);
    }

    [Fact]
    public void Row_count_changes_with_month_shape()
    {
        // 2026-02-01 は日曜、28日まで → ちょうど4行
        var (calendar, labels) = Create();
        for (var i = 0; i < 9; i++)
        {
            calendar.PreviousMonthCommand.Execute(null);
        }

        Assert.Equal("month:2026-2", labels.MonthTitle);
        Assert.Equal(4, labels.RowCount);
        Assert.Equal((3, 6), (CellOf(labels, 28).Row, CellOf(labels, 28).Column));
    }

    [Fact]
    public void Date_change_moves_today_mark()
    {
        var (calendar, labels) = Create();
        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 1, 0, TimeSpan.FromHours(9)));

        calendar.RefreshIfDateChanged();

        Assert.True(CellOf(labels, 28).IsToday);
        Assert.True(CellOf(labels, 28).IsEnabled);
        Assert.False(CellOf(labels, 27).IsToday);
    }

    [Fact]
    public void Unrelated_changes_do_not_rebuild()
    {
        var (calendar, labels) = Create();
        var cells = labels.Cells;
        var changes = TrackChanges(labels);

        calendar.Refresh(); // 同じ内容を読み直すと Calendar は新しいインスタンスになるが、HasStorageError などは変わらない
        _ = calendar.HasStorageError;

        // 文字が同じなら MonthTitle / MonthSummary は通知しない
        Assert.DoesNotContain(nameof(CalendarLabels.MonthTitle), changes);
        Assert.DoesNotContain(nameof(CalendarLabels.MonthSummary), changes);
        Assert.Equal(cells.Select(c => c.Description), labels.Cells.Select(c => c.Description));
    }

    [Fact]
    public void Dispose_stops_following_calendar()
    {
        var (calendar, labels) = Create();
        labels.Dispose();
        var changes = TrackChanges(labels);

        calendar.SetStatus(new DateOnly(2026, 11, 10), RecordStatus.Done);

        Assert.Empty(changes);
        Assert.Equal(RecordStatus.None, CellOf(labels, 10).Status);
        labels.Dispose(); // 2回目も例外にしない
    }

    [Fact]
    public void Texts_reject_null_values()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { SectionTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { MonthTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { MonthSummary = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PreviousMonth = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { NextMonth = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { WeekdayHeaders = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { DayDescription = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { StorageError = null! });
    }

    [Fact]
    public void Texts_require_seven_weekday_headers()
    {
        Assert.Throws<ArgumentException>(() => Texts with { WeekdayHeaders = ["a", "b", "c", "d", "e", "f"] });
        Assert.Throws<ArgumentException>(() => Texts with { WeekdayHeaders = ["a", "b", "c", "d", "e", "f", "g", "h"] });
        Assert.Throws<ArgumentException>(() => Texts with { WeekdayHeaders = ["a", "b", "c", null!, "e", "f", "g"] });
    }

    [Fact]
    public void Weekday_headers_are_copied_and_read_only()
    {
        var source = new[] { "a", "b", "c", "d", "e", "f", "g" };
        var texts = Texts with { WeekdayHeaders = source };
        source[0] = "changed";

        Assert.Equal("a", texts.WeekdayHeaders[0]);
        Assert.False(texts.WeekdayHeaders is string[]);
    }
}
