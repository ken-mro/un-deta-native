using System.ComponentModel;
using UnDeta.Core.Calendar;
using UnDeta.Core.Effects;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 月のカレンダー（SPEC「機能」4）: 月の移動（今月より先には進めない）、日付をタップしたときの記録シート
/// （出た／ちょっと出た／記録を消す／キャンセル、未来の日は押せない、閉じた後にマスが弾む）、ホームとの同期、保存の失敗。
/// </summary>
public sealed class CalendarViewModelTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private static readonly CalendarEditTexts Texts = DayRecordSheetViewModelTests.Texts;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly FakeDaySheetService _sheets = new();
    private readonly FakeMotionPreferences _motion = new();
    private readonly RecordRepository _repo;

    public CalendarViewModelTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private CalendarViewModel CreateLoaded(RecordRepository? repo = null)
    {
        var vm = new CalendarViewModel(repo ?? _repo, _clock, _sheets, _motion, Texts);
        vm.Refresh();
        return vm;
    }

    private static CalendarDay Cell(CalendarViewModel vm, int day) =>
        vm.Weeks.SelectMany(w => w).Single(c => c is not null && c.Day == day)!;

    private static List<string> TrackChanges(INotifyPropertyChanged vm)
    {
        var names = new List<string>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    private void SetNow(DateTimeOffset now) => _clock.Set(now);

    private static void CorruptDatabase(string path) =>
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

    // ---- コンストラクタ ----

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new CalendarViewModel(null!, _clock, _sheets, _motion, Texts));
        Assert.Throws<ArgumentNullException>(() => new CalendarViewModel(_repo, null!, _sheets, _motion, Texts));
        Assert.Throws<ArgumentNullException>(() => new CalendarViewModel(_repo, _clock, null!, _motion, Texts));
        Assert.Throws<ArgumentNullException>(() => new CalendarViewModel(_repo, _clock, _sheets, null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new CalendarViewModel(_repo, _clock, _sheets, _motion, null!));
    }

    [Fact]
    public void Constructor_ShowsCurrentMonthWithoutTouchingStorage()
    {
        // 起動を妨げないよう、読み込みは Refresh で行う
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new CalendarViewModel(uninitialized, _clock, _sheets, _motion, Texts);

        Assert.Equal(Day, vm.Today);
        Assert.Equal(2026, vm.Year);
        Assert.Equal(11, vm.Month);
        Assert.Equal("2026-11", vm.MonthKey);
        Assert.True(vm.IsCurrentMonth);
        Assert.Equal(0, vm.DoneCount);
        Assert.Equal(0, vm.LittleCount);
        Assert.False(vm.HasStorageError);
        Assert.False(File.Exists(_dir.File("other.db3")));
    }

    // ---- 表示 ----

    [Fact]
    public void Refresh_LoadsRecordsOfDisplayedMonth()
    {
        _repo.Set(new DateOnly(2026, 11, 3), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 10), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 20), RecordStatus.Little);
        _repo.Set(new DateOnly(2026, 10, 31), RecordStatus.Done); // 前の月は数えない

        var vm = CreateLoaded();

        Assert.Equal(2, vm.DoneCount);
        Assert.Equal(1, vm.LittleCount);
        Assert.Equal(RecordStatus.Done, Cell(vm, 3).Status);
        Assert.Equal(RecordStatus.Little, Cell(vm, 20).Status);
        Assert.Equal(RecordStatus.None, Cell(vm, 4).Status);
        Assert.True(Cell(vm, 27).IsToday);
        Assert.True(Cell(vm, 28).IsFuture);
        Assert.False(Cell(vm, 27).IsFuture);
    }

    [Fact]
    public void Refresh_WeeksStartOnSunday()
    {
        var vm = CreateLoaded();

        // 2026-11-01 は日曜日
        Assert.Equal(1, vm.Weeks[0][0]!.Day);
        Assert.All(vm.Weeks, w => Assert.Equal(7, w.Count));
    }

    [Fact]
    public void Refresh_NotifiesDerivedProperties()
    {
        var vm = new CalendarViewModel(_repo, _clock, _sheets, _motion, Texts);
        _repo.Set(Day, RecordStatus.Done);
        var names = TrackChanges(vm);

        vm.Refresh();

        Assert.Contains(nameof(CalendarViewModel.Calendar), names);
        Assert.Contains(nameof(CalendarViewModel.Weeks), names);
        Assert.Contains(nameof(CalendarViewModel.DoneCount), names);
        Assert.Contains(nameof(CalendarViewModel.LittleCount), names);
    }

    // ---- 月の移動 ----

    [Fact]
    public void CurrentMonth_CannotGoNext_CanGoPrevious()
    {
        var vm = CreateLoaded();

        Assert.False(vm.NextMonthCommand.CanExecute(null));
        Assert.True(vm.PreviousMonthCommand.CanExecute(null));
        Assert.False(vm.ShowCurrentMonthCommand.CanExecute(null));
    }

    [Fact]
    public void PreviousMonth_MovesAndLoadsThatMonth()
    {
        _repo.Set(new DateOnly(2026, 10, 5), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 10, 6), RecordStatus.Little);
        var vm = CreateLoaded();

        vm.PreviousMonthCommand.Execute(null);

        Assert.Equal("2026-10", vm.MonthKey);
        Assert.False(vm.IsCurrentMonth);
        Assert.Equal(1, vm.DoneCount);
        Assert.Equal(1, vm.LittleCount);
        Assert.Equal(RecordStatus.Done, Cell(vm, 5).Status);
        Assert.True(vm.NextMonthCommand.CanExecute(null));
        Assert.True(vm.ShowCurrentMonthCommand.CanExecute(null));
    }

    [Fact]
    public void PreviousMonth_AcrossYear()
    {
        var vm = CreateLoaded();

        for (var i = 0; i < 11; i++)
        {
            vm.PreviousMonthCommand.Execute(null);
        }

        Assert.Equal("2025-12", vm.MonthKey);
        Assert.Equal(2025, vm.Year);
        Assert.Equal(12, vm.Month);
    }

    [Fact]
    public void NextMonth_ReturnsTowardCurrentMonth_ButNotBeyond()
    {
        var vm = CreateLoaded();
        vm.PreviousMonthCommand.Execute(null);
        vm.PreviousMonthCommand.Execute(null);

        vm.NextMonthCommand.Execute(null);
        Assert.Equal("2026-10", vm.MonthKey);

        vm.NextMonthCommand.Execute(null);
        Assert.Equal("2026-11", vm.MonthKey);
        Assert.False(vm.NextMonthCommand.CanExecute(null));

        // CanExecute を無視して呼ばれても未来の月へは進まない
        vm.NextMonthCommand.Execute(null);
        Assert.Equal("2026-11", vm.MonthKey);
    }

    [Fact]
    public void NextMonth_DoesNotGoBeyondTodayEvenIfClockWentBack()
    {
        var vm = CreateLoaded();
        vm.PreviousMonthCommand.Execute(null); // 2026-10

        // 時計が戻って今日が 2026-10 になった
        SetNow(new DateTimeOffset(2026, 10, 15, 9, 0, 0, TimeSpan.FromHours(9)));
        vm.NextMonthCommand.Execute(null);

        Assert.Equal("2026-10", vm.MonthKey);
    }

    [Fact]
    public void ShowCurrentMonth_ReturnsToTodaysMonth()
    {
        var vm = CreateLoaded();
        vm.PreviousMonthCommand.Execute(null);
        vm.PreviousMonthCommand.Execute(null);

        vm.ShowCurrentMonthCommand.Execute(null);

        Assert.Equal("2026-11", vm.MonthKey);
        Assert.True(vm.IsCurrentMonth);
    }

    [Fact]
    public void MonthNavigation_RaisesCanExecuteChanged()
    {
        var vm = CreateLoaded();
        var nextChanged = 0;
        vm.NextMonthCommand.CanExecuteChanged += (_, _) => nextChanged++;

        vm.PreviousMonthCommand.Execute(null);

        Assert.True(nextChanged > 0);
    }

    [Fact]
    public void MonthNavigation_NotifiesMonthProperties()
    {
        var vm = CreateLoaded();
        var names = TrackChanges(vm);

        vm.PreviousMonthCommand.Execute(null);

        Assert.Contains(nameof(CalendarViewModel.Year), names);
        Assert.Contains(nameof(CalendarViewModel.Month), names);
        Assert.Contains(nameof(CalendarViewModel.MonthKey), names);
        Assert.Contains(nameof(CalendarViewModel.IsCurrentMonth), names);
    }

    [Fact]
    public void PreviousMonth_StopsAtFirstRepresentableMonth()
    {
        SetNow(new DateTimeOffset(1, 2, 10, 9, 0, 0, TimeSpan.Zero));
        var vm = CreateLoaded();

        vm.PreviousMonthCommand.Execute(null);
        Assert.Equal("0001-01", vm.MonthKey);
        Assert.False(vm.PreviousMonthCommand.CanExecute(null));

        vm.PreviousMonthCommand.Execute(null);
        Assert.Equal("0001-01", vm.MonthKey);
    }

    // ---- 日付が変わったとき ----

    [Fact]
    public void Refresh_KeepsDisplayedPastMonth()
    {
        var vm = CreateLoaded();
        vm.PreviousMonthCommand.Execute(null);

        vm.Refresh();

        Assert.Equal("2026-10", vm.MonthKey);
    }

    [Fact]
    public void Refresh_WhenClockWentBack_ClampsToTodaysMonth()
    {
        var vm = CreateLoaded();

        SetNow(new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.FromHours(9)));
        vm.Refresh();

        Assert.Equal("2026-09", vm.MonthKey);
        Assert.False(vm.NextMonthCommand.CanExecute(null));
    }

    [Fact]
    public void RefreshIfDateChanged_SameDay_DoesNothing()
    {
        var vm = CreateLoaded();
        var names = TrackChanges(vm);

        Assert.False(vm.RefreshIfDateChanged());
        Assert.Empty(names);
    }

    [Fact]
    public void RefreshIfDateChanged_NextDay_UpdatesToday()
    {
        var vm = CreateLoaded();

        SetNow(new DateTimeOffset(2026, 11, 28, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        Assert.Equal(new DateOnly(2026, 11, 28), vm.Today);
        Assert.True(Cell(vm, 28).IsToday);
        Assert.False(Cell(vm, 28).IsFuture);
        Assert.False(Cell(vm, 27).IsToday);
    }

    [Fact]
    public void RefreshIfDateChanged_NewMonth_FollowsWhenShowingCurrentMonth()
    {
        SetNow(new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.FromHours(9)));
        var vm = CreateLoaded();

        SetNow(new DateTimeOffset(2026, 12, 1, 0, 0, 1, TimeSpan.FromHours(9)));
        Assert.True(vm.RefreshIfDateChanged());

        Assert.Equal("2026-12", vm.MonthKey);
        Assert.True(vm.IsCurrentMonth);
    }

    [Fact]
    public void RefreshIfDateChanged_NewMonth_KeepsPastMonthButAllowsNext()
    {
        SetNow(new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.FromHours(9)));
        var vm = CreateLoaded();
        vm.PreviousMonthCommand.Execute(null); // 2026-10

        SetNow(new DateTimeOffset(2026, 12, 1, 0, 0, 1, TimeSpan.FromHours(9)));
        vm.RefreshIfDateChanged();

        Assert.Equal("2026-10", vm.MonthKey);
        vm.NextMonthCommand.Execute(null);
        vm.NextMonthCommand.Execute(null);
        Assert.Equal("2026-12", vm.MonthKey);
    }

    // ---- 修正（直接の操作） ----

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void SetStatus_PastDay_SavesAndUpdates(RecordStatus status)
    {
        var vm = CreateLoaded();
        var date = new DateOnly(2026, 11, 3);

        Assert.True(vm.SetStatus(date, status));

        Assert.Equal(status, _repo.Get(date));
        Assert.Equal(status, Cell(vm, 3).Status);
        Assert.Equal(status == RecordStatus.Done ? 1 : 0, vm.DoneCount);
        Assert.Equal(status == RecordStatus.Little ? 1 : 0, vm.LittleCount);
    }

    [Fact]
    public void SetStatus_Today_IsAllowed()
    {
        var vm = CreateLoaded();

        Assert.True(vm.SetStatus(Day, RecordStatus.Little));
        Assert.Equal(RecordStatus.Little, _repo.Get(Day));
    }

    [Fact]
    public void SetStatus_ChangesExistingRecord()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.True(vm.SetStatus(date, RecordStatus.Little));

        Assert.Equal(RecordStatus.Little, _repo.Get(date));
        Assert.Equal(0, vm.DoneCount);
        Assert.Equal(1, vm.LittleCount);
    }

    [Fact]
    public void SetStatus_SameStatus_ReturnsFalseAndDoesNotRaise()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Done);
        var vm = CreateLoaded();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        Assert.False(vm.SetStatus(date, RecordStatus.Done));
        Assert.Equal(0, changes);
    }

    [Fact]
    public void SetStatus_FutureDay_IsRejected()
    {
        var vm = CreateLoaded();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        Assert.False(vm.SetStatus(Day.AddDays(1), RecordStatus.Done));

        Assert.Equal(RecordStatus.None, _repo.Get(Day.AddDays(1)));
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(RecordStatus.None)]
    [InlineData((RecordStatus)2)]
    [InlineData((RecordStatus)99)]
    public void SetStatus_InvalidStatus_Throws(RecordStatus status)
    {
        var vm = CreateLoaded();

        Assert.Throws<ArgumentOutOfRangeException>(() => vm.SetStatus(new DateOnly(2026, 11, 3), status));
        Assert.Equal(0, _repo.Count());
    }

    [Fact]
    public void SetStatus_DayInOtherMonth_SavesButKeepsDisplayedMonth()
    {
        var vm = CreateLoaded();

        Assert.True(vm.SetStatus(new DateOnly(2026, 10, 3), RecordStatus.Done));

        Assert.Equal("2026-11", vm.MonthKey);
        Assert.Equal(RecordStatus.Done, _repo.Get(new DateOnly(2026, 10, 3)));
    }

    [Fact]
    public void ClearRecord_DeletesAndUpdates()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.True(vm.ClearRecord(date));

        Assert.Equal(RecordStatus.None, _repo.Get(date));
        Assert.Equal(RecordStatus.None, Cell(vm, 3).Status);
        Assert.Equal(0, vm.DoneCount);
    }

    [Fact]
    public void ClearRecord_NothingRecorded_ReturnsFalseAndDoesNotRaise()
    {
        var vm = CreateLoaded();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        Assert.False(vm.ClearRecord(new DateOnly(2026, 11, 3)));
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ClearRecord_FutureDay_IsRejected()
    {
        // 未来の記録（時計を戻した等で残っていても）はカレンダーから触らない
        var future = Day.AddDays(2);
        _repo.Set(future, RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.False(vm.ClearRecord(future));
        Assert.Equal(RecordStatus.Done, _repo.Get(future));
    }

    [Fact]
    public void RecordsChanged_RaisedOnSetAndClear_NotOnRefreshOrNavigation()
    {
        var vm = CreateLoaded();
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.Refresh();
        vm.PreviousMonthCommand.Execute(null);
        vm.NextMonthCommand.Execute(null);
        Assert.Equal(0, changes);

        vm.SetStatus(new DateOnly(2026, 11, 3), RecordStatus.Done);
        Assert.Equal(1, changes);

        vm.ClearRecord(new DateOnly(2026, 11, 3));
        Assert.Equal(2, changes);
    }

    // ---- 記録シート ----

    [Fact]
    public async Task EditDay_ShowsSheetForThatDay()
    {
        var vm = CreateLoaded();
        _sheets.EnqueueChoice(null);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        var sheet = Assert.Single(_sheets.Shown);
        Assert.Equal(new DateOnly(2026, 11, 3), sheet.Date);
        Assert.Equal("title:2026-11-03", sheet.Title);
        Assert.Equal("done", sheet.DoneText);
        Assert.Equal("little", sheet.LittleText);
        Assert.Equal("clear", sheet.ClearText);
        Assert.Equal("cancel", sheet.CancelText);
        Assert.False(sheet.CanClear);
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public async Task EditDay_SheetEmphasisesRecordedStatus(RecordStatus status)
    {
        _repo.Set(new DateOnly(2026, 11, 3), status);
        var vm = CreateLoaded();
        _sheets.EnqueueChoice(null);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        var sheet = Assert.Single(_sheets.Shown);
        Assert.Equal(status == RecordStatus.Done, sheet.IsDoneCurrent);
        Assert.Equal(status == RecordStatus.Little, sheet.IsLittleCurrent);
        Assert.True(sheet.CanClear);
    }

    [Theory]
    [InlineData(DaySheetChoice.Done, RecordStatus.Done)]
    [InlineData(DaySheetChoice.Little, RecordStatus.Little)]
    public async Task EditDay_ChoosingCharacter_SavesAndBumpsCell(DaySheetChoice choice, RecordStatus expected)
    {
        var vm = CreateLoaded();
        var changes = 0;
        var bumped = new List<DateOnly>();
        vm.RecordsChanged += (_, _) => changes++;
        vm.DayBumped += (_, d) => bumped.Add(d);
        _sheets.EnqueueChoice(choice);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(expected, _repo.Get(new DateOnly(2026, 11, 3)));
        Assert.Equal(expected, Cell(vm, 3).Status);
        Assert.Equal(1, changes);
        Assert.Equal([new DateOnly(2026, 11, 3)], bumped);
    }

    [Fact]
    public async Task EditDay_ChoosingCharacter_CelebratesWithHomeTexts()
    {
        var vm = CreateLoaded();
        CelebrationEffect? effect = null;
        _sheets.Enqueue(sheet =>
        {
            sheet.CelebrationShown += (_, e) => effect = e;
            sheet.ChooseLittleCommand.Execute(null);
            return Task.CompletedTask;
        });

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.NotNull(effect);
        Assert.Equal("yay-little", effect.Text);
        Assert.True(effect.IsAnimated);
    }

    [Fact]
    public async Task EditDay_WithReduceMotion_CelebratesQuietly()
    {
        _motion.IsReduceMotionEnabled = true;
        var vm = CreateLoaded();
        CelebrationEffect? effect = null;
        _sheets.Enqueue(sheet =>
        {
            sheet.CelebrationShown += (_, e) => effect = e;
            sheet.ChooseDoneCommand.Execute(null);
            return Task.CompletedTask;
        });

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.False(effect!.IsAnimated);
        Assert.Empty(effect.Sparkles);
    }

    [Fact]
    public async Task EditDay_SavesRightAway_AndBumpsOnlyAfterSheetCloses()
    {
        // 演出の間にカレンダー（シートの後ろ）が変わり、閉じてからマスが弾む
        var vm = CreateLoaded();
        var bumped = 0;
        vm.DayBumped += (_, _) => bumped++;
        var close = new TaskCompletionSource();
        _sheets.Enqueue(sheet =>
        {
            sheet.ChooseDoneCommand.Execute(null);
            return close.Task;
        });

        var editing = vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.False(editing.IsCompleted);
        Assert.Equal(RecordStatus.Done, _repo.Get(new DateOnly(2026, 11, 3)));
        Assert.Equal(RecordStatus.Done, Cell(vm, 3).Status);
        Assert.Equal(0, bumped);

        close.SetResult();
        await editing;

        Assert.Equal(1, bumped);
    }

    [Fact]
    public async Task EditDay_ChoosingSameStatus_KeepsRecordAndStillBumps()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Done);
        var vm = CreateLoaded();
        var changes = 0;
        var bumped = 0;
        vm.RecordsChanged += (_, _) => changes++;
        vm.DayBumped += (_, _) => bumped++;
        _sheets.EnqueueChoice(DaySheetChoice.Done);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(RecordStatus.Done, _repo.Get(date));
        Assert.Equal(0, changes);
        Assert.Equal(1, bumped);
    }

    [Fact]
    public async Task EditDay_ChoosingClear_DeletesWithoutBump()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Little);
        var vm = CreateLoaded();
        var bumped = 0;
        vm.DayBumped += (_, _) => bumped++;
        _sheets.EnqueueChoice(DaySheetChoice.Clear);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(RecordStatus.None, _repo.Get(date));
        Assert.Equal(0, vm.LittleCount);
        Assert.Equal(0, bumped);
    }

    [Fact]
    public async Task EditDay_Cancel_ChangesNothing()
    {
        var date = new DateOnly(2026, 11, 3);
        _repo.Set(date, RecordStatus.Done);
        var vm = CreateLoaded();
        var changes = 0;
        var bumped = 0;
        vm.RecordsChanged += (_, _) => changes++;
        vm.DayBumped += (_, _) => bumped++;
        _sheets.EnqueueChoice(null);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Equal(RecordStatus.Done, _repo.Get(date));
        Assert.Equal(0, changes);
        Assert.Equal(0, bumped);
    }

    [Fact]
    public async Task EditDay_DismissedSheet_ChangesNothing()
    {
        // 外側のタップ・戻るボタン（サービスが Cancel を呼ぶ）
        var vm = CreateLoaded();

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Single(_sheets.Shown);
        Assert.Equal(0, _repo.Count());
    }

    [Fact]
    public async Task EditDay_SheetClosedWithoutAnyChoice_IsTreatedAsCancel()
    {
        // サービスが Cancel を呼び忘れても待ち続けない
        var vm = CreateLoaded();
        _sheets.Enqueue(_ => Task.CompletedTask);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.Null(await _sheets.Shown[0].Result);
        Assert.Equal(0, _repo.Count());
    }

    [Fact]
    public async Task EditDay_Today_IsAllowed()
    {
        var vm = CreateLoaded();
        _sheets.EnqueueChoice(DaySheetChoice.Done);

        Assert.True(vm.EditDayCommand.CanExecute(Cell(vm, 27)));
        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 27));

        Assert.Equal(RecordStatus.Done, _repo.Get(Day));
    }

    [Fact]
    public async Task EditDay_FutureDay_CannotExecuteAndShowsNoSheet()
    {
        var vm = CreateLoaded();
        var future = Cell(vm, 28);

        Assert.False(vm.EditDayCommand.CanExecute(future));
        await vm.EditDayCommand.ExecuteAsync(future); // CanExecute を無視して呼ばれても

        Assert.Empty(_sheets.Shown);
        Assert.Equal(0, _repo.Count());
    }

    [Fact]
    public async Task EditDay_Null_CannotExecuteAndShowsNoSheet()
    {
        var vm = CreateLoaded();

        Assert.False(vm.EditDayCommand.CanExecute(null));
        await vm.EditDayCommand.ExecuteAsync(null);

        Assert.Empty(_sheets.Shown);
    }

    [Fact]
    public async Task EditDay_StaleCellThatBecameFuture_IsRejected()
    {
        // 表示中のマスは過去でも、時計が戻って押した時点では未来になっている
        var vm = CreateLoaded();
        var cell = Cell(vm, 20);
        SetNow(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.FromHours(9)));

        await vm.EditDayCommand.ExecuteAsync(cell);

        Assert.Empty(_sheets.Shown);
        Assert.Equal(0, _repo.Count());
    }

    [Fact]
    public async Task EditDay_UsesCellDateEvenAfterNavigatingAway()
    {
        var vm = CreateLoaded();
        var cell = Cell(vm, 3);
        vm.PreviousMonthCommand.Execute(null);
        _sheets.EnqueueChoice(DaySheetChoice.Done);

        await vm.EditDayCommand.ExecuteAsync(cell);

        Assert.Equal(RecordStatus.Done, _repo.Get(new DateOnly(2026, 11, 3)));
        Assert.Equal("2026-10", vm.MonthKey);
    }

    [Fact]
    public async Task EditDay_WhileSheetIsOpen_CannotOpenAnother()
    {
        var vm = CreateLoaded();
        var close = new TaskCompletionSource();
        _sheets.Enqueue(sheet =>
        {
            sheet.Cancel();
            return close.Task;
        });

        var editing = vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.False(vm.EditDayCommand.CanExecute(Cell(vm, 4)));
        close.SetResult();
        await editing;
        Assert.True(vm.EditDayCommand.CanExecute(Cell(vm, 4)));
    }

    // ---- ホームとの同期 ----

    [Fact]
    public void SyncWith_HomeRecord_UpdatesCalendar()
    {
        var calendar = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = calendar.SyncWith(home);

        home.RecordDoneCommand.Execute(null);
        Assert.Equal(RecordStatus.Done, Cell(calendar, 27).Status);
        Assert.Equal(1, calendar.DoneCount);

        home.UndoTodayCommand.Execute(null);
        Assert.Equal(RecordStatus.None, Cell(calendar, 27).Status);
    }

    [Fact]
    public void SyncWith_CalendarEditOfToday_UpdatesHome()
    {
        var calendar = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = calendar.SyncWith(home);

        calendar.SetStatus(Day, RecordStatus.Little);
        Assert.Equal(RecordStatus.Little, home.TodayStatus);

        calendar.ClearRecord(Day);
        Assert.Equal(RecordStatus.None, home.TodayStatus);
    }

    [Fact]
    public void SyncWith_CalendarEditOfPastDay_UpdatesHomeDaysSinceLast()
    {
        var calendar = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = calendar.SyncWith(home);
        Assert.Null(home.DaysSinceLast);

        calendar.SetStatus(Day.AddDays(-3), RecordStatus.Done);

        Assert.Equal(3, home.DaysSinceLast);
    }

    [Fact]
    public void SyncWith_DoesNotCelebrateOnHome()
    {
        var calendar = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        var celebrations = 0;
        home.Celebrated += (_, _) => celebrations++;
        using var _ = calendar.SyncWith(home);

        calendar.SetStatus(Day, RecordStatus.Done);

        Assert.Equal(0, celebrations);
    }

    [Fact]
    public void SyncWith_KeepsDisplayedMonth()
    {
        var calendar = CreateLoaded();
        calendar.PreviousMonthCommand.Execute(null);
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = calendar.SyncWith(home);

        home.RecordDoneCommand.Execute(null);

        Assert.Equal("2026-10", calendar.MonthKey);
    }

    [Fact]
    public void SyncWith_Dispose_Unsubscribes()
    {
        var calendar = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        var sync = calendar.SyncWith(home);
        sync.Dispose();
        sync.Dispose(); // 2回目も安全

        home.RecordDoneCommand.Execute(null);
        Assert.Equal(RecordStatus.None, Cell(calendar, 27).Status);

        calendar.SetStatus(Day.AddDays(-1), RecordStatus.Done);
        calendar.ClearRecord(Day);
        Assert.Equal(RecordStatus.Done, home.TodayStatus);
    }

    [Fact]
    public void SyncWith_RejectsNull()
    {
        var calendar = CreateLoaded();

        Assert.Throws<ArgumentNullException>(() => calendar.SyncWith((HomeViewModel)null!));
    }

    // ---- 保存の失敗 ----

    [Fact]
    public void Refresh_WhenStorageFails_SetsErrorAndDoesNotThrow()
    {
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new CalendarViewModel(uninitialized, _clock, _sheets, _motion, Texts);

        vm.Refresh();

        Assert.True(vm.HasStorageError);
        Assert.Equal("2026-11", vm.MonthKey);
    }

    [Fact]
    public void Navigation_WhenStorageFails_KeepsMonthAndSetsError()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = CreateLoaded(repo);

        CorruptDatabase(path);
        vm.PreviousMonthCommand.Execute(null);

        Assert.True(vm.HasStorageError);
        Assert.Equal("2026-11", vm.MonthKey);
    }

    [Fact]
    public void SetStatus_WhenStorageFails_KeepsStateAndDoesNotRaise()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        repo.Set(new DateOnly(2026, 11, 3), RecordStatus.Done);
        var vm = CreateLoaded(repo);
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        CorruptDatabase(path);

        Assert.False(vm.SetStatus(new DateOnly(2026, 11, 4), RecordStatus.Done));
        Assert.False(vm.ClearRecord(new DateOnly(2026, 11, 3)));
        Assert.True(vm.HasStorageError);
        Assert.Equal(1, vm.DoneCount);
        Assert.Equal(RecordStatus.Done, Cell(vm, 3).Status);
        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task EditDay_WhenStorageFails_SetsErrorAndDoesNotThrow()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = CreateLoaded(repo);
        CorruptDatabase(path);
        var bumped = 0;
        vm.DayBumped += (_, _) => bumped++;
        _sheets.EnqueueChoice(DaySheetChoice.Done);

        await vm.EditDayCommand.ExecuteAsync(Cell(vm, 3));

        Assert.True(vm.HasStorageError);
        Assert.Equal(RecordStatus.None, Cell(vm, 3).Status);
        Assert.Equal(0, bumped);
    }

    [Fact]
    public void StorageError_ClearedAfterSuccessfulRefresh()
    {
        var path = _dir.File("flaky.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = new CalendarViewModel(repo, _clock, _sheets, _motion, Texts);
        var good = File.ReadAllBytes(path);

        CorruptDatabase(path);
        vm.Refresh();
        Assert.True(vm.HasStorageError);

        File.WriteAllBytes(path, good);
        vm.Refresh();
        Assert.False(vm.HasStorageError);
    }
}
