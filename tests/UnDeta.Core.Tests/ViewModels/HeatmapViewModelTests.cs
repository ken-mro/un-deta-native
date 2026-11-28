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
/// 直近1年のヒートマップ（SPEC「機能」5）: 1年分の表示データ（週の列・月の見出し・状態）、
/// 読み上げ用の文言（「直近1年で『出た』日: N日（ちょっと M日）」）、見るだけ（コマンドなし）、
/// 日付が変わったときの更新、ホーム・カレンダーとの同期、保存の失敗。
/// </summary>
public sealed class HeatmapViewModelTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private static readonly HeatmapTexts Texts = new((done, little) => $"done={done};little={little}");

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
        Assert.Equal(Day, vm.EndDate);
        Assert.Equal(Day.AddDays(-(YearHeatmap.DayCount - 1)), vm.StartDate);
        Assert.Equal(0, vm.DoneCount);
        Assert.Equal(0, vm.LittleCount);
        Assert.Equal(0, vm.RecordedCount);
        Assert.Equal("done=0;little=0", vm.AccessibleSummary);
        Assert.False(vm.HasStorageError);
        Assert.False(File.Exists(_dir.File("other.db3")));
        Assert.All(vm.Weeks.SelectMany(w => w).OfType<HeatmapDay>(), c => Assert.Equal(RecordStatus.None, c.Status));
    }

    // ---- 1年分の表示データ ----

    [Fact]
    public void Refresh_LoadsRecordsOfLastYear()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-1), RecordStatus.Little);
        _repo.Set(Day.AddDays(-364), RecordStatus.Done); // 範囲の最初の日
        _repo.Set(Day.AddDays(-365), RecordStatus.Done); // 範囲外

        var vm = CreateLoaded();

        Assert.Equal(RecordStatus.Done, Cell(vm, Day).Status);
        Assert.Equal(RecordStatus.Little, Cell(vm, Day.AddDays(-1)).Status);
        Assert.Equal(RecordStatus.Done, Cell(vm, Day.AddDays(-364)).Status);
        Assert.DoesNotContain(vm.Weeks.SelectMany(w => w), c => c is not null && c.DateOnly == Day.AddDays(-365));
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
        var expected = YearHeatmap.Build(_repo.GetAll(), Day);

        Assert.Equal(expected.Weeks.Count, vm.Weeks.Count);
        Assert.Equal(expected.MonthLabels, vm.MonthLabels);
        Assert.Equal(
            expected.Weeks.SelectMany(w => w).Select(c => c?.Date),
            vm.Weeks.SelectMany(w => w).Select(c => c?.Date));
        Assert.Equal(
            expected.Weeks.SelectMany(w => w).Select(c => c?.Status),
            vm.Weeks.SelectMany(w => w).Select(c => c?.Status));
        Assert.Same(vm.Heatmap.Weeks, vm.Weeks);
        Assert.Same(vm.Heatmap.MonthLabels, vm.MonthLabels);
    }

    [Fact]
    public void Weeks_AreSundayStartColumnsEndingWithToday()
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
        Assert.Equal(YearHeatmap.DayCount, vm.Weeks.SelectMany(w => w).Count(c => c is not null));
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
        })
        {
            Assert.Contains(name, changes);
        }
    }

    [Fact]
    public void IsViewOnly_HasNoCommands()
    {
        // SPEC: 見るだけ（タップしても反応しない）
        var commands = typeof(HeatmapViewModel).GetProperties()
            .Where(p => typeof(System.Windows.Input.ICommand).IsAssignableFrom(p.PropertyType));

        Assert.Empty(commands);
    }

    // ---- 読み上げ用の文言 ----

    [Fact]
    public void AccessibleSummary_UsesCountsOfLastYear()
    {
        _repo.Set(Day, RecordStatus.Done);
        _repo.Set(Day.AddDays(-10), RecordStatus.Done);
        _repo.Set(Day.AddDays(-20), RecordStatus.Little);
        _repo.Set(Day.AddDays(-400), RecordStatus.Little); // 範囲外は数えない

        var vm = CreateLoaded();

        Assert.Equal("done=2;little=1", vm.AccessibleSummary);
    }

    [Fact]
    public void AccessibleSummary_PassesDoneThenLittleToFormatter()
    {
        var calls = new List<(int Done, int Little)>();
        var texts = new HeatmapTexts((d, l) =>
        {
            calls.Add((d, l));
            return "x";
        });
        _repo.Set(Day, RecordStatus.Little);
        var vm = new HeatmapViewModel(_repo, _clock, texts);
        vm.Refresh();

        Assert.Equal("x", vm.AccessibleSummary);
        Assert.Equal((0, 1), calls[^1]);
    }

    [Fact]
    public void AccessibleSummary_DoesNotContainDates()
    {
        // 読み上げはまとめの件数だけ（個々の日付を並べない）
        _repo.Set(Day, RecordStatus.Done);
        var vm = CreateLoaded();

        Assert.DoesNotContain("2026", vm.AccessibleSummary);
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
    public void RefreshIfDateChanged_NextDay_ShiftsRange()
    {
        _repo.Set(Day.AddDays(-364), RecordStatus.Done); // 今日の範囲の最初の日
        _repo.Set(Day, RecordStatus.Little);
        var vm = CreateLoaded();
        Assert.Equal(1, vm.DoneCount);

        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(vm.RefreshIfDateChanged());
        var next = new DateOnly(2026, 11, 28);
        Assert.Equal(next, vm.Today);
        Assert.Equal(next, vm.EndDate);
        Assert.Equal(next.AddDays(-364), vm.StartDate);
        Assert.Equal(0, vm.DoneCount); // 範囲から外れた
        Assert.Equal(1, vm.LittleCount);
        Assert.True(Cell(vm, next).IsToday);
        Assert.False(Cell(vm, Day).IsToday);
        Assert.Equal("done=0;little=1", vm.AccessibleSummary);
    }

    [Fact]
    public void Refresh_ClockMovedBack_FollowsClock()
    {
        var vm = CreateLoaded();
        _clock.Set(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(9)));
        _repo.Set(Day, RecordStatus.Done); // 未来になった日は範囲外

        vm.Refresh();

        Assert.Equal(new DateOnly(2026, 11, 20), vm.EndDate);
        Assert.Equal(0, vm.DoneCount);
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
        Assert.Equal("done=1;little=0", heatmap.AccessibleSummary);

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
