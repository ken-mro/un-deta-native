using UnDeta.Core.Calendar;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// カレンダーの「まとめて記録」（オーナー承認済みの SPEC 追記、文案は HUMAN_TODO.md）:
/// 見出し付近のボタンで入り、「出た」／「ちょっと出た」の選択と「完了」。その間は日付をタップしても記録シートを出さず、
/// 選んだ種類で直接記録する（選んだ種類で記録済みの日は未記録に戻し、別の種類の日は選んだ種類に変える）。
/// なぞると、なぞり始めのマスで決めて（選んだ種類で記録済みのマスから始めたら解除、それ以外は記録）なぞった日をまとめて変える。
/// 未来の日は対象外。変わったマスは弾む（<see cref="CalendarViewModel.DayBumped"/>）。
/// </summary>
public sealed class CalendarBulkModeTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 11, 27);

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly FakeDaySheetService _sheets = new();
    private readonly RecordRepository _repo;

    public CalendarBulkModeTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private static DateOnly D(int day) => new(2026, 11, day);

    private CalendarViewModel CreateLoaded(RecordRepository? repo = null)
    {
        var vm = new CalendarViewModel(repo ?? _repo, _clock, _sheets, new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        vm.Refresh();
        return vm;
    }

    private CalendarViewModel CreateInBulk(RecordStatus kind = RecordStatus.Done)
    {
        var vm = CreateLoaded();
        vm.StartBulkCommand.Execute(null);
        if (kind == RecordStatus.Little)
        {
            vm.ChooseBulkLittleCommand.Execute(null);
        }
        return vm;
    }

    private static CalendarDay Cell(CalendarViewModel vm, int day) =>
        vm.Weeks.SelectMany(w => w).Single(c => c is not null && c.Day == day)!;

    private static List<DateOnly> TrackBumps(CalendarViewModel vm)
    {
        var bumped = new List<DateOnly>();
        vm.DayBumped += (_, d) => bumped.Add(d);
        return bumped;
    }

    // ---- モードの出入りと種類の選択 ----

    [Fact]
    public void Starts_outside_bulk_mode()
    {
        var vm = CreateLoaded();

        Assert.False(vm.IsBulkMode);
        Assert.True(vm.IsNotBulkMode);
        Assert.True(vm.StartBulkCommand.CanExecute(null));
        Assert.False(vm.FinishBulkCommand.CanExecute(null));
    }

    [Fact]
    public void Start_enters_bulk_mode_with_done_selected()
    {
        var vm = CreateLoaded();
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        vm.StartBulkCommand.Execute(null);

        Assert.True(vm.IsBulkMode);
        Assert.False(vm.IsNotBulkMode);
        Assert.Equal(RecordStatus.Done, vm.BulkStatus);
        Assert.True(vm.IsBulkDone);
        Assert.False(vm.IsBulkLittle);
        Assert.False(vm.StartBulkCommand.CanExecute(null));
        Assert.True(vm.FinishBulkCommand.CanExecute(null));
        Assert.Contains(nameof(CalendarViewModel.IsBulkMode), changed);
        Assert.Contains(nameof(CalendarViewModel.IsNotBulkMode), changed);
    }

    [Fact]
    public void Choosing_little_and_done_switches_the_kind()
    {
        var vm = CreateInBulk();
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? "");

        vm.ChooseBulkLittleCommand.Execute(null);
        Assert.Equal(RecordStatus.Little, vm.BulkStatus);
        Assert.True(vm.IsBulkLittle);
        Assert.False(vm.IsBulkDone);
        Assert.Contains(nameof(CalendarViewModel.IsBulkDone), changed);
        Assert.Contains(nameof(CalendarViewModel.IsBulkLittle), changed);

        vm.ChooseBulkDoneCommand.Execute(null);
        Assert.Equal(RecordStatus.Done, vm.BulkStatus);
        Assert.True(vm.IsBulkDone);
    }

    [Fact]
    public void Finish_leaves_bulk_mode_and_next_start_selects_done_again()
    {
        var vm = CreateInBulk(RecordStatus.Little);

        vm.FinishBulkCommand.Execute(null);
        Assert.False(vm.IsBulkMode);
        Assert.True(vm.StartBulkCommand.CanExecute(null));

        vm.StartBulkCommand.Execute(null);
        Assert.Equal(RecordStatus.Done, vm.BulkStatus);
    }

    [Fact]
    public void Month_navigation_stays_usable_in_bulk_mode()
    {
        var vm = CreateInBulk();

        vm.PreviousMonthCommand.Execute(null);
        Assert.Equal("2026-10", vm.MonthKey);
        Assert.True(vm.IsBulkMode);

        vm.TapInBulk(new DateOnly(2026, 10, 5));
        Assert.Equal(RecordStatus.Done, _repo.Get(new DateOnly(2026, 10, 5)));
    }

    // ---- タップ（読み上げのダブルタップも同じ） ----

    [Fact]
    public async Task Tapping_a_day_in_bulk_mode_records_directly_without_the_sheet()
    {
        var vm = CreateInBulk();
        var bumped = TrackBumps(vm);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Empty(_sheets.Shown);
        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.Done, Cell(vm, 3).Status);
        Assert.Equal([D(3)], bumped);
    }

    [Fact]
    public async Task Tapping_a_day_with_the_chosen_kind_clears_it()
    {
        _repo.Set(D(3), RecordStatus.Little);
        var vm = CreateInBulk(RecordStatus.Little);
        var bumped = TrackBumps(vm);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));
        Assert.Equal([D(3)], bumped);
    }

    [Fact]
    public async Task Tapping_a_day_with_the_other_kind_changes_it_to_the_chosen_kind()
    {
        _repo.Set(D(3), RecordStatus.Done);
        var vm = CreateInBulk(RecordStatus.Little);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(RecordStatus.Little, _repo.Get(D(3)));
    }

    [Fact]
    public void Tapping_a_future_day_does_nothing()
    {
        var vm = CreateInBulk();
        var bumped = TrackBumps(vm);

        Assert.False(vm.TapInBulk(D(28)));

        Assert.Equal(RecordStatus.None, _repo.Get(D(28)));
        Assert.Empty(bumped);
    }

    [Fact]
    public void Tap_in_bulk_is_ignored_outside_bulk_mode()
    {
        var vm = CreateLoaded();

        Assert.False(vm.TapInBulk(D(3)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));
    }

    [Fact]
    public async Task Tapping_outside_bulk_mode_still_shows_the_sheet()
    {
        var vm = CreateInBulk();
        vm.FinishBulkCommand.Execute(null);
        _sheets.EnqueueChoice(null);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Single(_sheets.Shown);
    }

    // ---- なぞる ----

    [Fact]
    public void Stroke_from_an_empty_day_records_every_day_it_passes()
    {
        _repo.Set(D(4), RecordStatus.Little);
        _repo.Set(D(5), RecordStatus.Done);
        var vm = CreateInBulk();
        var bumped = TrackBumps(vm);

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.ContinueBulkStroke(D(5));
        vm.ContinueBulkStroke(D(6));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.Done, _repo.Get(D(4)));
        Assert.Equal(RecordStatus.Done, _repo.Get(D(5)));
        Assert.Equal(RecordStatus.Done, _repo.Get(D(6)));
        // 変わったマスだけ弾む（5日はもともと「出た」）
        Assert.Equal([D(3), D(4), D(6)], bumped);
    }

    [Fact]
    public void Stroke_from_a_day_with_the_chosen_kind_clears_every_day_it_passes()
    {
        _repo.Set(D(3), RecordStatus.Little);
        _repo.Set(D(4), RecordStatus.Done);
        _repo.Set(D(6), RecordStatus.Little);
        var vm = CreateInBulk(RecordStatus.Little);
        var bumped = TrackBumps(vm);

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.ContinueBulkStroke(D(5));
        vm.ContinueBulkStroke(D(6));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(4))); // 別の種類でも解除する
        Assert.Equal(RecordStatus.None, _repo.Get(D(5)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(6)));
        Assert.Equal([D(3), D(4), D(6)], bumped);
    }

    [Fact]
    public void Stroke_from_a_day_with_the_other_kind_records_the_chosen_kind()
    {
        _repo.Set(D(3), RecordStatus.Done);
        _repo.Set(D(4), RecordStatus.Little);
        var vm = CreateInBulk(RecordStatus.Little);

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.Little, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.Little, _repo.Get(D(4))); // 解除にはならない
    }

    [Fact]
    public void Passing_the_same_day_again_in_one_stroke_does_not_toggle_it_back()
    {
        var vm = CreateInBulk();
        var bumped = TrackBumps(vm);

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.ContinueBulkStroke(D(3));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
        Assert.Equal([D(3), D(4)], bumped);
    }

    [Fact]
    public void A_stroke_of_one_day_behaves_like_a_tap()
    {
        _repo.Set(D(3), RecordStatus.Done);
        var vm = CreateInBulk();

        vm.BeginBulkStroke(D(3));
        vm.EndBulkStroke();
        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));

        vm.BeginBulkStroke(D(3));
        vm.EndBulkStroke();
        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
    }

    [Fact]
    public void Future_days_in_a_stroke_are_ignored()
    {
        var vm = CreateInBulk();

        vm.BeginBulkStroke(D(26));
        vm.ContinueBulkStroke(D(27));
        vm.ContinueBulkStroke(D(28));
        vm.ContinueBulkStroke(D(29));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.Done, _repo.Get(D(26)));
        Assert.Equal(RecordStatus.Done, _repo.Get(D(27)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(28)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(29)));
    }

    [Fact]
    public void A_stroke_starting_on_a_future_day_is_decided_by_the_first_past_day()
    {
        _repo.Set(D(27), RecordStatus.Done);
        _repo.Set(D(26), RecordStatus.Done);
        var vm = CreateInBulk();

        vm.BeginBulkStroke(D(28));
        vm.ContinueBulkStroke(D(27));
        vm.ContinueBulkStroke(D(26));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.None, _repo.Get(D(27)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(26)));
    }

    [Fact]
    public void Each_stroke_decides_again_from_its_first_day()
    {
        var vm = CreateInBulk();

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.EndBulkStroke();

        vm.BeginBulkStroke(D(4));
        vm.ContinueBulkStroke(D(5));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(4)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(5)));
    }

    [Fact]
    public void Continue_without_begin_does_nothing()
    {
        var vm = CreateInBulk();

        vm.ContinueBulkStroke(D(3));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));
    }

    [Fact]
    public void Strokes_are_ignored_outside_bulk_mode()
    {
        var vm = CreateLoaded();

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.EndBulkStroke();

        Assert.Equal(RecordStatus.None, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(4)));
    }

    [Fact]
    public void Finishing_during_a_stroke_ends_it()
    {
        var vm = CreateInBulk();

        vm.BeginBulkStroke(D(3));
        vm.FinishBulkCommand.Execute(null);
        vm.ContinueBulkStroke(D(4));

        Assert.Equal(RecordStatus.Done, _repo.Get(D(3)));
        Assert.Equal(RecordStatus.None, _repo.Get(D(4)));
        Assert.False(vm.IsBulkStrokeActive);
    }

    [Fact]
    public void Stroke_state_is_reported_while_dragging()
    {
        var vm = CreateInBulk();

        Assert.False(vm.IsBulkStrokeActive);
        vm.BeginBulkStroke(D(3));
        Assert.True(vm.IsBulkStrokeActive);
        vm.EndBulkStroke();
        Assert.False(vm.IsBulkStrokeActive);
    }

    // ---- ほかの画面との同期・保存の失敗 ----

    [Fact]
    public void Bulk_changes_raise_records_changed_and_update_home()
    {
        var vm = CreateInBulk();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = vm.SyncWith(home);
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.BeginBulkStroke(D(26));
        vm.ContinueBulkStroke(Today);
        vm.EndBulkStroke();

        Assert.Equal(1, changes);
        Assert.Equal(RecordStatus.Done, home.TodayStatus);
        Assert.Equal(2, vm.DoneCount);
    }

    /// <summary>
    /// なぞっている間は、カレンダーより上（ホームの「前回の『出た』から N日」・「今日の記録を取り消す」）を変えない。
    /// 変えると1列の画面ではカレンダーが上下にずれ、指が別の行のマスに当たるため。指を離したら1回だけ知らせる。
    /// カレンダー自身のマスはなぞっている間も変わる。
    /// </summary>
    [Fact]
    public void Records_changed_is_held_while_stroking_and_raised_once_on_end()
    {
        var vm = CreateInBulk();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = vm.SyncWith(home);
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.BeginBulkStroke(D(25));
        vm.ContinueBulkStroke(D(26));
        vm.ContinueBulkStroke(Today);

        Assert.Equal(0, changes);
        Assert.Equal(RecordStatus.None, home.TodayStatus);
        Assert.Null(home.DaysSinceLast);
        Assert.Equal(RecordStatus.Done, Cell(vm, 26).Status);

        vm.EndBulkStroke();

        Assert.Equal(1, changes);
        Assert.Equal(RecordStatus.Done, home.TodayStatus);
    }

    [Fact]
    public void Stroke_without_changes_raises_no_records_changed()
    {
        _repo.Set(D(26), RecordStatus.Done);
        var vm = CreateInBulk();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.BeginBulkStroke(D(28)); // 未来の日だけ
        vm.EndBulkStroke();

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Finishing_bulk_mode_mid_stroke_flushes_held_change()
    {
        var vm = CreateInBulk();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.BeginBulkStroke(D(26));
        vm.FinishBulkCommand.Execute(null);

        Assert.Equal(1, changes);
    }

    [Fact]
    public void Tap_in_bulk_raises_records_changed_once()
    {
        var vm = CreateInBulk();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        Assert.True(vm.TapInBulk(D(26)));

        Assert.Equal(1, changes);
    }

    [Fact]
    public void Storage_failure_in_bulk_mode_sets_error_without_throwing_or_bumping()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = CreateLoaded(repo);
        vm.StartBulkCommand.Execute(null);
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");
        var bumped = TrackBumps(vm);

        vm.BeginBulkStroke(D(3));
        vm.ContinueBulkStroke(D(4));
        vm.EndBulkStroke();
        Assert.False(vm.TapInBulk(D(5)));

        Assert.True(vm.HasStorageError);
        Assert.Empty(bumped);
    }
}
