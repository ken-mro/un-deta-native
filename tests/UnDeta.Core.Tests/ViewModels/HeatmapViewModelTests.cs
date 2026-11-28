using System.ComponentModel;
using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 1年（1月〜12月）ごとのヒートマップ（SPEC「機能」5 の改訂）: 表示中の年の表示データ（週の列・月の見出し・状態・未来）、
/// 年の切り替え（最初は今年、戻れるのはいちばん古い記録がある年まで、今年より先へは進めない）、
/// 読み上げ用の文言（「YYYY年に『出た』日: N日（ちょっと M日）」）、見るだけ（マスの操作はなく、年の切り替えだけ）、
/// 日付が変わったときの更新、ホーム・カレンダー・復元との同期（復元で古い年がなくなったら年を詰める）、保存の失敗。
/// （旧仕様の「直近1年」のテストは、この仕様に合わせて改めた）
/// </summary>
public sealed class HeatmapViewModelTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private static readonly HeatmapTexts Texts = new((year, done, little) => $"year={year};done={done};little={little}");

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public HeatmapViewModelTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private HeatmapViewModel CreateLoaded(RecordRepository? repo = null)
    {
        var vm = new HeatmapViewModel(repo ?? _repo, _clock, Texts);
        vm.Refresh();
        return vm;
    }

    private static HeatmapDay Cell(HeatmapViewModel vm, DateOnly date) =>
        vm.Weeks.SelectMany(w => w).Single(c => c is not null && c.DateOnly == date)!;

    private static List<string> TrackChanges(INotifyPropertyChanged vm)
    {
        var names = new List<string>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    private static void CorruptDatabase(string path) =>
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

    // ---- コンストラクタ ----

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new HeatmapViewModel(null!, _clock, Texts));
        Assert.Throws<ArgumentNullException>(() => new HeatmapViewModel(_repo, null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new HeatmapViewModel(_repo, _clock, null!));
    }

    [Fact]
    public void Texts_RejectsNullSummary()
    {
        Assert.Throws<ArgumentNullException>(() => new HeatmapTexts(null!));
    }

    [Fact]
    public void Constructor_ShowsEmptyYearWithoutTouchingStorage()
    {
        // 起動を妨げないよう、読み込みは Refresh で行う
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new HeatmapViewModel(uninitialized, _clock, Texts);

        Assert.Equal(Day, vm.Today);
        Assert.Equal(2026, vm.Year);
        Assert.Equal(2026, vm.MinYear);
        Assert.True(vm.IsCurrentYear);
        Assert.False(vm.CanGoPrevious);
        Assert.False(vm.CanGoNext);
        Assert.Equal(new DateOnly(2026, 1, 1), vm.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), vm.EndDate);
        Assert.Equal(0, vm.DoneCount);
        Assert.Equal(0, vm.LittleCount);
        Assert.Equal(0, vm.RecordedCount);
        Assert.Equal("year=2026;done=0;little=0", vm.AccessibleSummary);
        Assert.False(vm.HasStorageError);
        Assert.False(File.Exists(_dir.File("other.db3")));
        Assert.All(vm.Weeks.SelectMany(w => w).OfType<HeatmapDay>(), c => Assert.Equal(RecordStatus.None, c.Status));
    }

    // ---- 1年分の表示データ ----

    [Fact]
    public void Refresh_LoadsRecordsOfCurrentYear()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-1), RecordStatus.Little);
        _repo.Set(new DateOnly(2026, 1, 1), RecordStatus.Done); // 今年の最初の日
        _repo.Set(new DateOnly(2025, 12, 31), RecordStatus.Done); // 前の年（最初は今年なので出さない）

        var vm = CreateLoaded();

        Assert.Equal(2026, vm.Year);
        Assert.Equal(RecordStatus.Done, Cell(vm, Day).Status);
        Assert.Equal(RecordStatus.Little, Cell(vm, Day.AddDays(-1)).Status);
        Assert.Equal(RecordStatus.Done, Cell(vm, new DateOnly(2026, 1, 1)).Status);
        Assert.DoesNotContain(vm.Weeks.SelectMany(w => w), c => c is not null && c.DateOnly == new DateOnly(2025, 12, 31));
        Assert.Equal(2, vm.DoneCount);
        Assert.Equal(1, vm.LittleCount);
        Assert.Equal(3, vm.RecordedCount);
        Assert.False(vm.HasStorageError);
    }

    [Fact]
    public void Refresh_MatchesYearHeatmapBuild()
    {
        _repo.Set(new DateOnly(2026, 1, 1), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 6, 15), RecordStatus.Little);

        var vm = CreateLoaded();
        var expected = YearHeatmap.Build(_repo.GetAll(), 2026, Day);

        Assert.Equal(expected.Weeks.Count, vm.Weeks.Count);
        Assert.Equal(expected.MonthLabels, vm.MonthLabels);
        Assert.Equal(
            expected.Weeks.SelectMany(w => w).Select(c => c?.Date),
            vm.Weeks.SelectMany(w => w).Select(c => c?.Date));
        Assert.Equal(
            expected.Weeks.SelectMany(w => w).Select(c => c?.Status),
            vm.Weeks.SelectMany(w => w).Select(c => c?.Status));
        Assert.Equal(
            expected.Weeks.SelectMany(w => w).Select(c => c?.IsFuture),
            vm.Weeks.SelectMany(w => w).Select(c => c?.IsFuture));
        Assert.Same(vm.Heatmap.Weeks, vm.Weeks);
        Assert.Same(vm.Heatmap.MonthLabels, vm.MonthLabels);
    }

    [Fact]
    public void Weeks_AreSundayStartColumnsOfTheWholeYear()
    {
        var vm = CreateLoaded();

        Assert.All(vm.Weeks, w => Assert.Equal(7, w.Count));
        Assert.All(vm.Weeks, w =>
        {
            for (var d = 0; d < 7; d++)
            {
                if (w[d] is { } cell)
                {
                    Assert.Equal((DayOfWeek)d, cell.DateOnly.DayOfWeek);
                }
            }
        });
        var today = Cell(vm, Day);
        Assert.True(today.IsToday);
        Assert.Single(vm.Weeks.SelectMany(w => w), c => c is { IsToday: true });
        Assert.Equal(365, vm.Weeks.SelectMany(w => w).Count(c => c is not null));
        // 今日より先（11月28日〜12月31日）は未来
        Assert.True(Cell(vm, Day.AddDays(1)).IsFuture);
        Assert.False(today.IsFuture);
    }

    [Fact]
    public void Refresh_RaisesPropertyChangedForDisplayedValues()
    {
        var vm = new HeatmapViewModel(_repo, _clock, Texts);
        _repo.Set(Day, RecordStatus.Done);
        var changes = TrackChanges(vm);

        vm.Refresh();

        foreach (var name in new[]
        {
            nameof(HeatmapViewModel.Heatmap), nameof(HeatmapViewModel.Weeks), nameof(HeatmapViewModel.MonthLabels),
            nameof(HeatmapViewModel.DoneCount), nameof(HeatmapViewModel.LittleCount),
            nameof(HeatmapViewModel.RecordedCount), nameof(HeatmapViewModel.AccessibleSummary),
            nameof(HeatmapViewModel.StartDate), nameof(HeatmapViewModel.EndDate),
            nameof(HeatmapViewModel.Year),
        })
        {
            Assert.Contains(name, changes);
        }
    }

    [Fact]
    public void IsViewOnly_HasOnlyYearCommands()
    {
        // SPEC: 見るだけ（マスをタップしても反応しない）。コマンドは年の切り替えの ‹ › だけ
        var commands = typeof(HeatmapViewModel).GetProperties()
            .Where(p => typeof(System.Windows.Input.ICommand).IsAssignableFrom(p.PropertyType))
            .Select(p => p.Name)
            .Order();

        Assert.Equal([nameof(HeatmapViewModel.NextYearCommand), nameof(HeatmapViewModel.PreviousYearCommand)], commands);
    }

    // ---- 年の切り替え ----

    [Fact]
    public void WithoutRecords_OnlyCurrentYear()
    {
        var vm = CreateLoaded();

        Assert.Equal(2026, vm.MinYear);
        Assert.False(vm.CanGoPrevious);
        Assert.False(vm.CanGoNext);
        Assert.False(vm.PreviousYearCommand.CanExecute(null));
        Assert.False(vm.NextYearCommand.CanExecute(null));

        vm.PreviousYearCommand.Execute(null);
        vm.NextYearCommand.Execute(null);
        Assert.Equal(2026, vm.Year);
    }

    [Fact]
    public void RecordsOnlyThisYear_OnlyCurrentYear()
    {
        _repo.Set(new DateOnly(2026, 1, 1), RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.Equal(2026, vm.MinYear);
        Assert.False(vm.CanGoPrevious);
    }

    [Fact]
    public void CanGoBackToTheYearOfTheOldestRecord()
    {
        _repo.Set(new DateOnly(2024, 12, 30), RecordStatus.Little); // いちばん古い記録
        _repo.Set(new DateOnly(2025, 6, 1), RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.Equal(2024, vm.MinYear);
        Assert.Equal(2026, vm.Year); // 最初は今年
        Assert.True(vm.CanGoPrevious);
        Assert.False(vm.CanGoNext); // 今年より先へは進めない

        vm.PreviousYearCommand.Execute(null);
        Assert.Equal(2025, vm.Year);
        Assert.False(vm.IsCurrentYear);
        Assert.True(vm.CanGoPrevious);
        Assert.True(vm.CanGoNext);

        vm.PreviousYearCommand.Execute(null);
        Assert.Equal(2024, vm.Year);
        Assert.False(vm.CanGoPrevious);
        Assert.False(vm.PreviousYearCommand.CanExecute(null));
        vm.PreviousYearCommand.Execute(null);
        Assert.Equal(2024, vm.Year);

        vm.NextYearCommand.Execute(null);
        vm.NextYearCommand.Execute(null);
        Assert.Equal(2026, vm.Year);
        Assert.True(vm.IsCurrentYear);
        Assert.False(vm.NextYearCommand.CanExecute(null));
        vm.NextYearCommand.Execute(null);
        Assert.Equal(2026, vm.Year);
    }

    [Fact]
    public void PastYear_ShowsThatYearsRecordsAndCounts()
    {
        _repo.Set(new DateOnly(2025, 1, 1), RecordStatus.Done);
        _repo.Set(new DateOnly(2025, 12, 31), RecordStatus.Little);
        _repo.Set(new DateOnly(2025, 12, 30), RecordStatus.Little);
        _repo.Set(Day, RecordStatus.Done); // 今年
        var vm = CreateLoaded();

        vm.PreviousYearCommand.Execute(null);

        Assert.Equal(new DateOnly(2025, 1, 1), vm.StartDate);
        Assert.Equal(new DateOnly(2025, 12, 31), vm.EndDate);
        Assert.Equal(RecordStatus.Done, Cell(vm, new DateOnly(2025, 1, 1)).Status);
        Assert.Equal(RecordStatus.Little, Cell(vm, new DateOnly(2025, 12, 31)).Status);
        Assert.Equal(1, vm.DoneCount);
        Assert.Equal(2, vm.LittleCount);
        Assert.Equal("year=2025;done=1;little=2", vm.AccessibleSummary);
        // 過去の年には今日も未来もない
        Assert.DoesNotContain(vm.Weeks.SelectMany(w => w), c => c is { IsToday: true } or { IsFuture: true });
    }

    [Fact]
    public void YearChange_NotifiesYearAndCommands()
    {
        _repo.Set(new DateOnly(2025, 3, 3), RecordStatus.Done);
        var vm = CreateLoaded();
        var changes = TrackChanges(vm);
        var nextChanged = 0;
        vm.NextYearCommand.CanExecuteChanged += (_, _) => nextChanged++;

        vm.PreviousYearCommand.Execute(null);

        Assert.Contains(nameof(HeatmapViewModel.Year), changes);
        Assert.Contains(nameof(HeatmapViewModel.IsCurrentYear), changes);
        Assert.Contains(nameof(HeatmapViewModel.CanGoNext), changes);
        Assert.Contains(nameof(HeatmapViewModel.AccessibleSummary), changes);
        Assert.True(nextChanged > 0);
    }

    [Fact]
    public void MinYearChange_NotifiesCanGoPrevious()
    {
        var vm = CreateLoaded();
        var changes = TrackChanges(vm);
        var previousChanged = 0;
        vm.PreviousYearCommand.CanExecuteChanged += (_, _) => previousChanged++;

        _repo.Set(new DateOnly(2025, 3, 3), RecordStatus.Done);
        vm.Refresh();

        Assert.Contains(nameof(HeatmapViewModel.MinYear), changes);
        Assert.Contains(nameof(HeatmapViewModel.CanGoPrevious), changes);
        Assert.True(previousChanged > 0);
    }

    [Fact]
    public void Refresh_KeepsTheSelectedYear()
    {
        // タブの切り替え・サイズの変更・ほかの画面での記録の変更で読み直しても、選んだ年は変わらない
        _repo.Set(new DateOnly(2024, 5, 5), RecordStatus.Done);
        var vm = CreateLoaded();
        vm.PreviousYearCommand.Execute(null);

        _repo.Set(new DateOnly(2025, 5, 6), RecordStatus.Little);
        vm.Refresh();

        Assert.Equal(2025, vm.Year);
        Assert.Equal(1, vm.LittleCount);
    }

    [Fact]
    public void Refresh_OlderRecordAdded_ExtendsMinYear()
    {
        var vm = CreateLoaded();
        Assert.False(vm.CanGoPrevious);

        _repo.Set(new DateOnly(2023, 2, 2), RecordStatus.Done); // カレンダーで過去の月に記録した
        vm.Refresh();

        Assert.Equal(2023, vm.MinYear);
        Assert.True(vm.CanGoPrevious);
        Assert.Equal(2026, vm.Year);
    }

    [Fact]
    public void Refresh_OldYearsRemoved_ClampsSelectedYear()
    {
        // 復元（上書き）などで古い年の記録がなくなったら、表示中の年をいちばん古い記録の年に詰める
        _repo.Set(new DateOnly(2023, 1, 1), RecordStatus.Done);
        _repo.Set(new DateOnly(2025, 7, 7), RecordStatus.Done);
        var vm = CreateLoaded();
        vm.PreviousYearCommand.Execute(null);
        vm.PreviousYearCommand.Execute(null);
        vm.PreviousYearCommand.Execute(null);
        Assert.Equal(2023, vm.Year);

        _repo.Delete(new DateOnly(2023, 1, 1));
        vm.Refresh();
        Assert.Equal(2025, vm.MinYear);
        Assert.Equal(2025, vm.Year);
        Assert.False(vm.CanGoPrevious);

        _repo.Delete(new DateOnly(2025, 7, 7));
        vm.Refresh();
        Assert.Equal(2026, vm.MinYear);
        Assert.Equal(2026, vm.Year);
        Assert.True(vm.IsCurrentYear);
    }

    [Fact]
    public void PreviousYear_WhenStorageFails_KeepsYearAndSetsError()
    {
        var path = _dir.File("broken-nav.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        repo.Set(new DateOnly(2025, 1, 1), RecordStatus.Done);
        var vm = CreateLoaded(repo);

        CorruptDatabase(path);
        vm.PreviousYearCommand.Execute(null);

        Assert.True(vm.HasStorageError);
        Assert.Equal(2026, vm.Year);
    }

    // ---- 読み上げ用の文言 ----

    [Fact]
    public void AccessibleSummary_UsesYearAndCountsOfTheShownYear()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-10), RecordStatus.Done);
        _repo.Set(Day.AddDays(-20), RecordStatus.Little);
        _repo.Set(new DateOnly(2025, 12, 31), RecordStatus.Little); // 前の年は数えない

        var vm = CreateLoaded();

        Assert.Equal("year=2026;done=2;little=1", vm.AccessibleSummary);
    }

    [Fact]
    public void AccessibleSummary_PassesYearThenDoneThenLittleToFormatter()
    {
        var calls = new List<(int Year, int Done, int Little)>();
        var texts = new HeatmapTexts((y, d, l) =>
        {
            calls.Add((y, d, l));
            return "x";
        });
        _repo.Set(Day, RecordStatus.Little);
        var vm = new HeatmapViewModel(_repo, _clock, texts);
        vm.Refresh();

        Assert.Equal("x", vm.AccessibleSummary);
        Assert.Equal((2026, 0, 1), calls[^1]);
    }

    [Fact]
    public void AccessibleSummary_DoesNotContainDates()
    {
        // 読み上げは年とまとめの件数だけ（個々の日付を並べない）
        _repo.Set(Day, RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.DoesNotContain("11", vm.AccessibleSummary);
        Assert.DoesNotContain("27", vm.AccessibleSummary);
    }

    // ---- 日付が変わったとき ----

    [Fact]
    public void RefreshIfDateChanged_SameDay_DoesNothing()
    {
        var vm = CreateLoaded();
        _repo.Set(Day, RecordStatus.Done);

        Assert.False(vm.RefreshIfDateChanged());
        Assert.Equal(0, vm.DoneCount);
    }

    [Fact]
    public void RefreshIfDateChanged_NextDay_MovesToday()
    {
        _repo.Set(Day, RecordStatus.Little);
        var vm = CreateLoaded();
        Assert.True(Cell(vm, Day.AddDays(1)).IsFuture);

        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        var next = new DateOnly(2026, 11, 28);
        Assert.Equal(next, vm.Today);
        Assert.Equal(2026, vm.Year);
        Assert.Equal(new DateOnly(2026, 1, 1), vm.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), vm.EndDate);
        Assert.Equal(1, vm.LittleCount);
        Assert.True(Cell(vm, next).IsToday);
        Assert.False(Cell(vm, next).IsFuture);
        Assert.False(Cell(vm, Day).IsToday);
        Assert.Equal("year=2026;done=0;little=1", vm.AccessibleSummary);
    }

    [Fact]
    public void RefreshIfDateChanged_NewYear_MovesToTheNewCurrentYear()
    {
        _repo.Set(Day, RecordStatus.Done);
        var vm = CreateLoaded();

        _clock.Set(new DateTimeOffset(2027, 1, 1, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        Assert.Equal(2027, vm.Year);
        Assert.True(vm.IsCurrentYear);
        Assert.Equal(2026, vm.MinYear);
        Assert.True(vm.CanGoPrevious);
        Assert.False(vm.CanGoNext);
    }

    [Fact]
    public void RefreshIfDateChanged_NewYear_KeepsAPastYearSelection()
    {
        _repo.Set(new DateOnly(2025, 1, 1), RecordStatus.Done);
        var vm = CreateLoaded();
        vm.PreviousYearCommand.Execute(null);

        _clock.Set(new DateTimeOffset(2027, 1, 1, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        Assert.Equal(2025, vm.Year);
        Assert.True(vm.CanGoNext);
    }

    [Fact]
    public void Refresh_ClockMovedBack_FollowsClock()
    {
        var vm = CreateLoaded();
        _clock.Set(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(9)));
        _repo.Set(Day, RecordStatus.Done); // 未来になった日は範囲外

        vm.Refresh();

        Assert.Equal(new DateOnly(2026, 11, 20), vm.Today);
        Assert.Equal(0, vm.DoneCount); // 未来になった日は数えない
        Assert.True(Cell(vm, Day).IsFuture);
    }

    [Fact]
    public void Refresh_ClockMovedBackAYear_ClampsToTheNewCurrentYear()
    {
        _repo.Set(Day, RecordStatus.Done); // 時計を戻すと未来の年の記録になる
        var vm = CreateLoaded();
        _clock.Set(new DateTimeOffset(2025, 6, 1, 9, 0, 0, TimeSpan.FromHours(9)));

        vm.Refresh();

        Assert.Equal(2025, vm.Year);
        Assert.Equal(2025, vm.MinYear); // 未来の年の記録があっても今年より先へは進めない
        Assert.False(vm.CanGoNext);
        Assert.False(vm.CanGoPrevious);
    }

    // ---- 同期 ----

    [Fact]
    public void SyncWith_HomeRecord_UpdatesHeatmap()
    {
        var heatmap = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        using var _ = heatmap.SyncWith(home);

        home.RecordDoneCommand.Execute(null);
        Assert.Equal(RecordStatus.Done, Cell(heatmap, Day).Status);
        Assert.Equal("year=2026;done=1;little=0", heatmap.AccessibleSummary);

        home.UndoTodayCommand.Execute(null);
        Assert.Equal(RecordStatus.None, Cell(heatmap, Day).Status);
        Assert.Equal(0, heatmap.DoneCount);
    }

    [Fact]
    public void SyncWith_CalendarEdit_UpdatesHeatmap()
    {
        var heatmap = CreateLoaded();
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(),
            DayRecordSheetViewModelTests.Texts);
        calendar.Refresh();
        using var _ = heatmap.SyncWith(calendar);

        calendar.SetStatus(Day.AddDays(-5), RecordStatus.Little);
        Assert.Equal(RecordStatus.Little, Cell(heatmap, Day.AddDays(-5)).Status);
        Assert.Equal(1, heatmap.LittleCount);

        calendar.ClearRecord(Day.AddDays(-5));
        Assert.Equal(0, heatmap.LittleCount);
    }

    [Fact]
    public void SyncWith_HomeAndCalendarTogether_AllStayInSync()
    {
        var heatmap = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(),
            DayRecordSheetViewModelTests.Texts);
        calendar.Refresh();
        using var a = calendar.SyncWith(home);
        using var b = heatmap.SyncWith(home);
        using var c = heatmap.SyncWith(calendar);

        calendar.SetStatus(Day, RecordStatus.Done);

        Assert.Equal(RecordStatus.Done, home.TodayStatus);
        Assert.Equal(1, heatmap.DoneCount);
    }

    [Fact]
    public void SyncWith_Dispose_Unsubscribes()
    {
        var heatmap = CreateLoaded();
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        home.Refresh();
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(),
            DayRecordSheetViewModelTests.Texts);
        calendar.Refresh();
        var s1 = heatmap.SyncWith(home);
        var s2 = heatmap.SyncWith(calendar);
        s1.Dispose();
        s1.Dispose(); // 2回目も安全
        s2.Dispose();

        home.RecordDoneCommand.Execute(null);
        calendar.SetStatus(Day.AddDays(-1), RecordStatus.Little);

        Assert.Equal(0, heatmap.DoneCount);
        Assert.Equal(0, heatmap.LittleCount);
    }

    [Fact]
    public void SyncWith_RejectsNull()
    {
        var heatmap = CreateLoaded();

        Assert.Throws<ArgumentNullException>(() => heatmap.SyncWith((HomeViewModel)null!));
        Assert.Throws<ArgumentNullException>(() => heatmap.SyncWith((CalendarViewModel)null!));
    }

    // ---- 保存の失敗 ----

    [Fact]
    public void Refresh_WhenStorageFails_SetsErrorAndDoesNotThrow()
    {
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = new HeatmapViewModel(uninitialized, _clock, Texts);

        vm.Refresh();

        Assert.True(vm.HasStorageError);
        Assert.Equal(0, vm.DoneCount);
    }

    [Fact]
    public void Refresh_WhenStorageFails_KeepsDisplayedValues()
    {
        var path = _dir.File("broken.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        repo.Set(Day, RecordStatus.Done);
        var vm = CreateLoaded(repo);

        CorruptDatabase(path);
        _clock.Set(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(9)));
        Assert.True(vm.RefreshIfDateChanged());

        Assert.True(vm.HasStorageError);
        Assert.Equal(Day, vm.Today); // 失敗したら表示中の日も変えない
        Assert.Equal(1, vm.DoneCount);
        Assert.Equal(RecordStatus.Done, Cell(vm, Day).Status);
    }

    [Fact]
    public void StorageError_ClearedAfterSuccessfulRefresh()
    {
        var path = _dir.File("flaky.db3");
        var repo = new RecordRepository(path, _clock);
        repo.Initialize();
        var vm = new HeatmapViewModel(repo, _clock, Texts);
        var good = File.ReadAllBytes(path);

        CorruptDatabase(path);
        vm.Refresh();
        Assert.True(vm.HasStorageError);

        File.WriteAllBytes(path, good);
        vm.Refresh();
        Assert.False(vm.HasStorageError);
    }
}
