using System.ComponentModel;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// ホーム（SPEC「機能」1〜3）: 今日の記録（出た／ちょっと出た）、取り消し、状態表示、前回からの日数、
/// 演出の種類（通常／控えめ）、日付が変わったときの更新。
/// </summary>
public sealed class HomeViewModelTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly FakeMotionPreferences _motion = new();
    private readonly RecordRepository _repo;

    public HomeViewModelTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private HomeViewModel CreateLoaded()
    {
        var vm = new HomeViewModel(_repo, _clock, _motion);
        vm.Refresh();
        return vm;
    }

    private static List<string> TrackChanges(INotifyPropertyChanged vm)
    {
        var names = new List<string>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    // ---- コンストラクタ ----

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new HomeViewModel(null!, _clock, _motion));
        Assert.Throws<ArgumentNullException>(() => new HomeViewModel(_repo, null!, _motion));
        Assert.Throws<ArgumentNullException>(() => new HomeViewModel(_repo, _clock, null!));
    }

    [Fact]
    public void Constructor_DoesNotTouchStorage()
    {
        // 起動を妨げないよう、読み込みは Refresh で行う（初期化前のリポジトリでも作れる）
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new HomeViewModel(uninitialized, _clock, _motion);

        Assert.Equal(Day, vm.Today);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Null(vm.DaysSinceLast);
        Assert.False(vm.HasStorageError);
        Assert.False(File.Exists(_dir.File("other.db3")));
    }

    // ---- 状態表示 ----

    [Fact]
    public void Refresh_Empty_ShowsNothingRecorded()
    {
        var vm = CreateLoaded();

        Assert.Equal(Day, vm.Today);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.False(vm.IsRecorded);
        Assert.False(vm.IsDone);
        Assert.False(vm.IsLittle);
        Assert.Null(vm.DaysSinceLast);
        Assert.False(vm.HasDaysSinceLast);
        Assert.False(vm.UndoTodayCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(RecordStatus.Done, true, false)]
    [InlineData(RecordStatus.Little, false, true)]
    public void Refresh_LoadsTodayStatus(RecordStatus status, bool isDone, bool isLittle)
    {
        _repo.Set(Day, status);

        var vm = CreateLoaded();

        Assert.Equal(status, vm.TodayStatus);
        Assert.True(vm.IsRecorded);
        Assert.Equal(isDone, vm.IsDone);
        Assert.Equal(isLittle, vm.IsLittle);
        Assert.True(vm.UndoTodayCommand.CanExecute(null));
    }

    // ---- 前回からの日数（SinceLastDone.ForDisplay と同じ） ----

    [Fact]
    public void DaysSinceLast_CountsFromLastRecord_IncludingLittle()
    {
        _repo.Set(Day.AddDays(-10), RecordStatus.Done);
        _repo.Set(Day.AddDays(-3), RecordStatus.Little);

        var vm = CreateLoaded();

        Assert.Equal(3, vm.DaysSinceLast);
        Assert.True(vm.HasDaysSinceLast);
    }

    [Fact]
    public void DaysSinceLast_HiddenWhenRecordedToday()
    {
        _repo.Set(Day.AddDays(-3), RecordStatus.Done);
        _repo.Set(Day, RecordStatus.Little);

        var vm = CreateLoaded();

        Assert.Null(vm.DaysSinceLast);
        Assert.False(vm.HasDaysSinceLast);
    }

    [Fact]
    public void DaysSinceLast_IgnoresFutureRecords()
    {
        _repo.Set(Day.AddDays(-2), RecordStatus.Done);
        _repo.Set(Day.AddDays(5), RecordStatus.Done);

        var vm = CreateLoaded();

        Assert.Equal(2, vm.DaysSinceLast);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
    }

    [Fact]
    public void DaysSinceLast_Yesterday_IsOne()
    {
        _repo.Set(Day.AddDays(-1), RecordStatus.Done);

        Assert.Equal(1, CreateLoaded().DaysSinceLast);
    }

    // ---- 記録 ----

    [Fact]
    public void RecordDone_SavesAndUpdatesState()
    {
        _repo.Set(Day.AddDays(-4), RecordStatus.Done);
        var vm = CreateLoaded();
        Assert.Equal(4, vm.DaysSinceLast);

        vm.RecordDoneCommand.Execute(null);

        Assert.Equal(RecordStatus.Done, _repo.Get(Day));
        Assert.Equal(RecordStatus.Done, vm.TodayStatus);
        Assert.True(vm.IsDone);
        Assert.Null(vm.DaysSinceLast);
        Assert.True(vm.UndoTodayCommand.CanExecute(null));
    }

    [Fact]
    public void RecordLittle_SavesAndUpdatesState()
    {
        var vm = CreateLoaded();

        vm.RecordLittleCommand.Execute(null);

        Assert.Equal(RecordStatus.Little, _repo.Get(Day));
        Assert.Equal(RecordStatus.Little, vm.TodayStatus);
        Assert.True(vm.IsLittle);
        Assert.False(vm.IsDone);
    }

    [Fact]
    public void Record_ReplacesOtherStatus()
    {
        var vm = CreateLoaded();

        vm.RecordLittleCommand.Execute(null);
        vm.RecordDoneCommand.Execute(null);
        Assert.Equal(RecordStatus.Done, _repo.Get(Day));
        Assert.Equal(RecordStatus.Done, vm.TodayStatus);

        vm.RecordLittleCommand.Execute(null);
        Assert.Equal(RecordStatus.Little, _repo.Get(Day));
        Assert.Equal(RecordStatus.Little, vm.TodayStatus);
        Assert.Equal(1, _repo.Count());
    }

    [Fact]
    public void Record_SameStatusAgain_KeepsSingleRecord()
    {
        var vm = CreateLoaded();

        vm.RecordDoneCommand.Execute(null);
        vm.RecordDoneCommand.Execute(null);

        Assert.Equal(RecordStatus.Done, _repo.Get(Day));
        Assert.Equal(1, _repo.Count());
    }

    [Fact]
    public void Record_DoesNotTouchOtherDays()
    {
        _repo.Set(Day.AddDays(-1), RecordStatus.Little);
        var vm = CreateLoaded();

        vm.RecordDoneCommand.Execute(null);
        vm.UndoTodayCommand.Execute(null);

        Assert.Equal(RecordStatus.Little, _repo.Get(Day.AddDays(-1)));
        Assert.Equal(1, _repo.Count());
    }

    [Fact]
    public void Record_RaisesPropertyChanged()
    {
        var vm = CreateLoaded();
        var changed = TrackChanges(vm);

        vm.RecordDoneCommand.Execute(null);

        Assert.Contains(nameof(HomeViewModel.TodayStatus), changed);
        Assert.Contains(nameof(HomeViewModel.IsRecorded), changed);
        Assert.Contains(nameof(HomeViewModel.IsDone), changed);
        Assert.Contains(nameof(HomeViewModel.IsLittle), changed);
    }

    [Fact]
    public void Record_RaisesUndoCanExecuteChanged()
    {
        var vm = CreateLoaded();
        var raised = 0;
        vm.UndoTodayCommand.CanExecuteChanged += (_, _) => raised++;

        vm.RecordDoneCommand.Execute(null);

        Assert.True(raised > 0);
    }

    // ---- 演出 ----

    [Theory]
    [InlineData(false, CelebrationStyle.Normal)]
    [InlineData(true, CelebrationStyle.Reduced)]
    public void RecordDone_CelebratesWithStyleFromMotionPreference(bool reduceMotion, CelebrationStyle expected)
    {
        _motion.IsReduceMotionEnabled = reduceMotion;
        var vm = CreateLoaded();
        var celebrations = new List<Celebration>();
        vm.Celebrated += (_, c) => celebrations.Add(c);

        vm.RecordDoneCommand.Execute(null);

        var c = Assert.Single(celebrations);
        Assert.Equal(CelebrationKind.Done, c.Kind);
        Assert.Equal(expected, c.Style);
    }

    [Fact]
    public void RecordLittle_CelebratesAsLittle()
    {
        var vm = CreateLoaded();
        var celebrations = new List<Celebration>();
        vm.Celebrated += (_, c) => celebrations.Add(c);

        vm.RecordLittleCommand.Execute(null);

        Assert.Equal(CelebrationKind.Little, Assert.Single(celebrations).Kind);
    }

    [Fact]
    public void Celebration_ReadsMotionPreferenceEachTime()
    {
        // 設定は実行中に変わりうる（IMotionPreferences の契約）
        var vm = CreateLoaded();
        var styles = new List<CelebrationStyle>();
        vm.Celebrated += (_, c) => styles.Add(c.Style);

        vm.RecordDoneCommand.Execute(null);
        _motion.IsReduceMotionEnabled = true;
        vm.RecordLittleCommand.Execute(null);
        _motion.IsReduceMotionEnabled = false;
        vm.RecordDoneCommand.Execute(null);

        Assert.Equal([CelebrationStyle.Normal, CelebrationStyle.Reduced, CelebrationStyle.Normal], styles);
    }

    [Fact]
    public void Celebration_RaisedAfterStateIsUpdated()
    {
        var vm = CreateLoaded();
        RecordStatus? statusAtCelebration = null;
        vm.Celebrated += (_, _) => statusAtCelebration = vm.TodayStatus;

        vm.RecordDoneCommand.Execute(null);

        Assert.Equal(RecordStatus.Done, statusAtCelebration);
    }

    [Fact]
    public void Undo_DoesNotCelebrate()
    {
        var vm = CreateLoaded();
        vm.RecordDoneCommand.Execute(null);
        var count = 0;
        vm.Celebrated += (_, _) => count++;

        vm.UndoTodayCommand.Execute(null);

        Assert.Equal(0, count);
    }

    // ---- 取り消し ----

    [Fact]
    public void UndoToday_DeletesTodayAndRestoresDaysSince()
    {
        _repo.Set(Day.AddDays(-2), RecordStatus.Done);
        var vm = CreateLoaded();
        vm.RecordDoneCommand.Execute(null);

        vm.UndoTodayCommand.Execute(null);

        Assert.Equal(RecordStatus.None, _repo.Get(Day));
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.False(vm.IsRecorded);
        Assert.Equal(2, vm.DaysSinceLast);
        Assert.False(vm.UndoTodayCommand.CanExecute(null));
    }

    [Fact]
    public void UndoToday_WhenNothingRecorded_DoesNothing()
    {
        _repo.Set(Day.AddDays(-1), RecordStatus.Done);
        var vm = CreateLoaded();

        vm.UndoTodayCommand.Execute(null);

        Assert.Equal(1, _repo.Count());
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.False(vm.HasStorageError);
    }

    // ---- 変更の通知（カレンダーなどとの同期用） ----

    [Fact]
    public void RecordsChanged_RaisedOnRecordAndUndo_NotOnRefresh()
    {
        var vm = CreateLoaded();
        var count = 0;
        vm.RecordsChanged += (_, _) => count++;

        vm.Refresh();
        Assert.Equal(0, count);

        vm.RecordDoneCommand.Execute(null);
        Assert.Equal(1, count);

        vm.UndoTodayCommand.Execute(null);
        Assert.Equal(2, count);

        vm.UndoTodayCommand.Execute(null); // 何もない
        Assert.Equal(2, count);
    }

    [Fact]
    public void Refresh_PicksUpChangesMadeElsewhere()
    {
        var vm = CreateLoaded();

        _repo.Set(Day, RecordStatus.Little); // カレンダーで今日を修正した
        vm.Refresh();

        Assert.Equal(RecordStatus.Little, vm.TodayStatus);
    }

    // ---- 日付が変わったとき ----

    [Fact]
    public void Refresh_AfterMidnight_MovesToNewDay()
    {
        var vm = CreateLoaded();
        vm.RecordDoneCommand.Execute(null);
        Assert.Null(vm.DaysSinceLast);

        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 0, 1, TimeSpan.FromHours(9)));
        vm.Refresh();

        Assert.Equal(Day.AddDays(1), vm.Today);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Equal(1, vm.DaysSinceLast);
        Assert.False(vm.UndoTodayCommand.CanExecute(null));
    }

    [Fact]
    public void RefreshIfDateChanged_SameDay_DoesNotReload()
    {
        var vm = CreateLoaded();
        _repo.Set(Day, RecordStatus.Done); // ほかの画面での変更

        _clock.Set(new DateTimeOffset(2026, 11, 27, 23, 59, 59, TimeSpan.FromHours(9)));
        Assert.False(vm.RefreshIfDateChanged());
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
    }

    [Fact]
    public void RefreshIfDateChanged_NewDay_Reloads()
    {
        _repo.Set(Day, RecordStatus.Done);
        var vm = CreateLoaded();
        var changed = TrackChanges(vm);

        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.FromHours(9)));
        Assert.True(vm.RefreshIfDateChanged());

        Assert.Equal(Day.AddDays(1), vm.Today);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Equal(1, vm.DaysSinceLast);
        Assert.Contains(nameof(HomeViewModel.Today), changed);
    }

    [Fact]
    public void RefreshIfDateChanged_ClockMovedBack_Reloads()
    {
        var vm = CreateLoaded();

        _clock.Set(new DateTimeOffset(2026, 11, 26, 23, 0, 0, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        Assert.Equal(Day.AddDays(-1), vm.Today);
    }

    [Fact]
    public void Record_AfterMidnightWithoutRefresh_RecordsOnNewDay()
    {
        // 画面が前日のままでも、押した時点の「今日」に記録する
        var vm = CreateLoaded();
        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 5, 0, TimeSpan.FromHours(9)));

        vm.RecordDoneCommand.Execute(null);

        Assert.Equal(RecordStatus.None, _repo.Get(Day));
        Assert.Equal(RecordStatus.Done, _repo.Get(Day.AddDays(1)));
        Assert.Equal(Day.AddDays(1), vm.Today);
        Assert.Equal(RecordStatus.Done, vm.TodayStatus);
    }

    [Fact]
    public void Undo_AfterMidnightWithoutRefresh_DoesNotDeleteShownDay()
    {
        // 前日の記録を表示したまま日付が変わったら、取り消しは前日を消さずに表示を新しい日にする
        var vm = CreateLoaded();
        vm.RecordDoneCommand.Execute(null);
        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 5, 0, TimeSpan.FromHours(9)));
        var changes = 0;
        vm.RecordsChanged += (_, _) => changes++;

        vm.UndoTodayCommand.Execute(null);

        Assert.Equal(RecordStatus.Done, _repo.Get(Day));
        Assert.Equal(Day.AddDays(1), vm.Today);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Equal(1, vm.DaysSinceLast);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(9, 30, 0, 14 * 3600 + 30 * 60)]
    [InlineData(23, 59, 59, 1)]
    [InlineData(0, 0, 0, 24 * 3600)]
    public void TimeUntilNextDay_IsUntilLocalMidnight(int hour, int minute, int second, int expectedSeconds)
    {
        _clock.Set(new DateTimeOffset(2026, 11, 27, hour, minute, second, TimeSpan.FromHours(9)));
        var vm = new HomeViewModel(_repo, _clock, _motion);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), vm.TimeUntilNextDay);
    }

    [Fact]
    public void TimeUntilNextDay_IsAlwaysPositive()
    {
        _clock.Set(new DateTimeOffset(2026, 11, 27, 23, 59, 59, TimeSpan.FromHours(9)).AddTicks(9_999_999));
        var vm = new HomeViewModel(_repo, _clock, _motion);

        Assert.True(vm.TimeUntilNextDay > TimeSpan.Zero);
    }

    // ---- 保存の失敗 ----

    [Fact]
    public void Refresh_WhenStorageFails_SetsErrorAndDoesNotThrow()
    {
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new HomeViewModel(uninitialized, _clock, _motion);

        vm.Refresh();

        Assert.True(vm.HasStorageError);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Null(vm.DaysSinceLast);
    }

    [Fact]
    public void Refresh_WhenDatabaseIsCorrupt_SetsError()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

        var vm = new HomeViewModel(repo, _clock, _motion);
        vm.Refresh();

        Assert.True(vm.HasStorageError);
    }

    [Fact]
    public void Record_WhenStorageFails_KeepsStateAndDoesNotCelebrate()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        repo.Set(Day.AddDays(-2), RecordStatus.Done);
        var vm = new HomeViewModel(repo, _clock, _motion);
        vm.Refresh();
        var celebrations = 0;
        var changes = 0;
        vm.Celebrated += (_, _) => celebrations++;
        vm.RecordsChanged += (_, _) => changes++;

        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");
        vm.RecordDoneCommand.Execute(null);

        Assert.True(vm.HasStorageError);
        Assert.Equal(RecordStatus.None, vm.TodayStatus);
        Assert.Equal(2, vm.DaysSinceLast);
        Assert.Equal(0, celebrations);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void StorageError_ClearedAfterSuccessfulRefresh()
    {
        var path = _dir.File("flaky.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = new HomeViewModel(repo, _clock, _motion);
        var good = File.ReadAllBytes(path);

        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");
        vm.Refresh();
        Assert.True(vm.HasStorageError);

        File.WriteAllBytes(path, good);
        vm.Refresh();
        Assert.False(vm.HasStorageError);
    }
}
