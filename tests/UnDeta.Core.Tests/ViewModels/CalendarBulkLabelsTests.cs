using System.ComponentModel;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 「まとめて記録」の画面側の判断（Core）: なぞった指の位置からマスを引く（<see cref="CalendarLabels.CellAt"/>）、
/// モード中のマスの読み上げのヒント（タップで何が起きるか）、種類の選択中を読み上げで伝えるヒント。
/// </summary>
public sealed class CalendarBulkLabelsTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public CalendarBulkLabelsTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private (CalendarViewModel Calendar, CalendarLabels Labels) Create()
    {
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var labels = new CalendarLabels(calendar, CalendarLabelsTests.Texts);
        calendar.Refresh();
        return (calendar, labels);
    }

    private static CalendarCell CellOf(CalendarLabels labels, int day) => labels.Cells.Single(c => c.Day.Day == day);

    // ---- 位置からマスを引く（2026年11月は日曜始まりで1日が日曜、5行） ----

    [Theory]
    [InlineData(10, 10, 1)] // 1行目・日曜
    [InlineData(69, 10, 2)] // 1行目・月曜（幅 420 / 7 = 60 なので 60〜120）
    [InlineData(419, 10, 7)] // 1行目・土曜の右端
    [InlineData(10, 59, 8)] // 2行目（高さ 290 / 5 = 58）
    [InlineData(69, 240, 30)] // 5行目・月曜
    public void Cell_at_maps_a_point_to_the_day_under_it(double x, double y, int expectedDay)
    {
        var (_, labels) = Create();

        var cell = labels.CellAt(x, y, 420, 290);

        Assert.NotNull(cell);
        Assert.Equal(expectedDay, cell!.Day.Day);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(10, -1)]
    [InlineData(420, 10)]
    [InlineData(10, 290)]
    [InlineData(400, 280)] // 5行目の土曜は空きマス
    public void Cell_at_returns_null_outside_the_grid_or_on_a_blank_cell(double x, double y)
    {
        var (_, labels) = Create();

        Assert.Null(labels.CellAt(x, y, 420, 290));
    }

    [Fact]
    public void Cell_at_returns_null_for_an_unmeasured_grid()
    {
        var (_, labels) = Create();

        Assert.Null(labels.CellAt(0, 0, 0, 0));
        Assert.Null(labels.CellAt(double.NaN, 10, 420, 290));
    }

    [Fact]
    public void Row_count_of_the_test_month()
    {
        var (_, labels) = Create();

        Assert.Equal(5, labels.RowCount);
        Assert.Equal(0, CellOf(labels, 1).Column);
    }

    // ---- 読み上げのヒント ----

    [Fact]
    public void Cells_have_no_hint_outside_bulk_mode()
    {
        var (_, labels) = Create();

        Assert.All(labels.Cells, c => Assert.Equal("", c.Hint));
    }

    [Fact]
    public void In_bulk_mode_cells_tell_what_a_tap_will_do()
    {
        _repo.Set(new DateOnly(2026, 11, 3), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 4), RecordStatus.Little);
        var (calendar, labels) = Create();

        calendar.StartBulkCommand.Execute(null);

        Assert.Equal("bulk-hint:Done:None", CellOf(labels, 2).Hint);
        Assert.Equal("bulk-hint:Done:Done", CellOf(labels, 3).Hint);
        Assert.Equal("bulk-hint:Done:Little", CellOf(labels, 4).Hint);
        Assert.Equal("", CellOf(labels, 28).Hint); // 未来の日は押せない

        calendar.ChooseBulkLittleCommand.Execute(null);
        Assert.Equal("bulk-hint:Little:Little", CellOf(labels, 4).Hint);

        calendar.FinishBulkCommand.Execute(null);
        Assert.Equal("", CellOf(labels, 4).Hint);
    }

    [Fact]
    public void Entering_bulk_mode_rebuilds_the_cells()
    {
        var (calendar, labels) = Create();
        var changed = new List<string>();
        ((INotifyPropertyChanged)labels).PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        calendar.StartBulkCommand.Execute(null);

        Assert.Contains(nameof(CalendarLabels.Cells), changed);
    }

    [Fact]
    public void Kind_hints_say_which_kind_is_selected()
    {
        var (calendar, labels) = Create();
        var changed = new List<string>();
        labels.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        calendar.StartBulkCommand.Execute(null);
        Assert.Equal("selected", labels.BulkDoneHint);
        Assert.Equal("", labels.BulkLittleHint);

        calendar.ChooseBulkLittleCommand.Execute(null);
        Assert.Equal("", labels.BulkDoneHint);
        Assert.Equal("selected", labels.BulkLittleHint);
        Assert.Contains(nameof(CalendarLabels.BulkDoneHint), changed);
        Assert.Contains(nameof(CalendarLabels.BulkLittleHint), changed);
    }

    [Fact]
    public void Bulk_texts_are_exposed_for_binding()
    {
        var (_, labels) = Create();

        Assert.Equal("bulk-start", labels.Texts.BulkStart);
        Assert.Equal("bulk-finish", labels.Texts.BulkFinish);
        Assert.Equal("bulk-instruction", labels.Texts.BulkInstruction);
        Assert.Equal("done", labels.Texts.BulkDone);
        Assert.Equal("little", labels.Texts.BulkLittle);
    }
}
