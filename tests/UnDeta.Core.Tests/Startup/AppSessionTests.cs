using Microsoft.Data.Sqlite;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Startup;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Tests.ViewModels;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.Startup;

/// <summary>
/// アプリの起動（SPEC「品質」: 起動が速いこと、DB の初期化はバックグラウンドで）:
/// DB のパス、コンストラクタでは DB に触れないこと、初期化 → 一時ファイルの掃除 → 各画面の読み込み、
/// 初期化の失敗（壊れた DB・新しいスキーマ）を例外にしないこと、画面どうしの同期の組み立てと解除。
/// </summary>
public sealed class AppSessionTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly FakeDialogService _dialogs = new();
    private readonly string _appData;
    private readonly string _cacheDir;
    private readonly string _dbPath;

    public AppSessionTests()
    {
        _appData = _dir.File("appdata");
        _cacheDir = _dir.File("cache");
        _dbPath = AppPaths.DatabasePath(_appData);
    }

    public void Dispose() => _dir.Dispose();

    private sealed record Parts(
        AppSession Session,
        RecordRepository Repository,
        HomeViewModel Home,
        CalendarViewModel Calendar,
        HeatmapViewModel Heatmap,
        BackupViewModel Backup);

    private Parts Create()
    {
        var repo = new RecordRepository(_dbPath, _clock);
        var home = new HomeViewModel(repo, _clock, new FakeMotionPreferences());
        var calendar = new CalendarViewModel(repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(),
            UnDeta.Core.Tests.ViewModels.DayRecordSheetViewModelTests.Texts);
        var heatmap = new HeatmapViewModel(repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        var exporter = new BackupExporter(repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(repo, exporter, _appData);
        var backup = new BackupViewModel(repo, _clock, exporter, restorer, new FakeFileShareService(),
            new FakeFilePickerService(), _dialogs, _cacheDir, TestBackupTexts.Default, TimeZoneInfo.Utc);
        var session = new AppSession(repo, _cacheDir, home, calendar, heatmap, backup);
        return new Parts(session, repo, home, calendar, heatmap, backup);
    }

    /// <summary>前回の起動で記録を残した DB を用意する。</summary>
    private void SeedDatabase(Action<RecordRepository> seed)
    {
        var repo = new RecordRepository(_dbPath, _clock);
        repo.Initialize();
        seed(repo);
    }

    private void SetUserVersion(int version)
    {
        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _dbPath, Pooling = false }.ToString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA user_version = {version}";
        cmd.ExecuteNonQuery();
    }

    // ---- DB のパス ----

    [Fact]
    public void DatabasePath_IsUndetaDb3InAppDataDirectory()
    {
        Assert.Equal("undeta.db3", AppPaths.DatabaseFileName);
        Assert.Equal(Path.Combine("data", "undeta.db3"), AppPaths.DatabasePath("data"));
    }

    [Fact]
    public void DatabasePath_RejectsEmptyDirectory()
    {
        Assert.Throws<ArgumentNullException>(() => AppPaths.DatabasePath(null!));
        Assert.Throws<ArgumentException>(() => AppPaths.DatabasePath(""));
    }

    [Fact]
    public void DatabaseFileName_MatchesBackupEntryName()
    {
        // バックアップ ZIP の中の DB と同じ名前（SPEC「データ」「バックアップ」）
        Assert.Equal(BackupFormat.DatabaseEntryName, AppPaths.DatabaseFileName);
    }

    // ---- コンストラクタ ----

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        var p = Create();
        Assert.Throws<ArgumentNullException>(() => new AppSession(null!, _cacheDir, p.Home, p.Calendar, p.Heatmap, p.Backup));
        Assert.Throws<ArgumentNullException>(() => new AppSession(p.Repository, null!, p.Home, p.Calendar, p.Heatmap, p.Backup));
        Assert.Throws<ArgumentException>(() => new AppSession(p.Repository, "", p.Home, p.Calendar, p.Heatmap, p.Backup));
        Assert.Throws<ArgumentNullException>(() => new AppSession(p.Repository, _cacheDir, null!, p.Calendar, p.Heatmap, p.Backup));
        Assert.Throws<ArgumentNullException>(() => new AppSession(p.Repository, _cacheDir, p.Home, null!, p.Heatmap, p.Backup));
        Assert.Throws<ArgumentNullException>(() => new AppSession(p.Repository, _cacheDir, p.Home, p.Calendar, null!, p.Backup));
        Assert.Throws<ArgumentNullException>(() => new AppSession(p.Repository, _cacheDir, p.Home, p.Calendar, p.Heatmap, null!));
    }

    [Fact]
    public void Constructor_DoesNotTouchStorage()
    {
        // 起動を妨げないよう、DB の作成・初期化は StartAsync で（バックグラウンドで）行う
        var p = Create();

        Assert.False(File.Exists(_dbPath));
        Assert.Equal(StartupState.NotStarted, p.Session.State);
        Assert.False(p.Session.IsStarted);
    }

    // ---- 起動 ----

    [Fact]
    public async Task StartAsync_CreatesDatabaseAndBecomesReady()
    {
        var p = Create();

        await p.Session.StartAsync();

        Assert.True(File.Exists(_dbPath));
        Assert.Equal(StartupState.Ready, p.Session.State);
        Assert.True(p.Session.IsStarted);
        Assert.False(p.Home.HasStorageError);
        Assert.False(p.Heatmap.HasStorageError);
        Assert.False(p.Backup.HasStorageError);
    }

    [Fact]
    public async Task StartAsync_LoadsExistingRecordsIntoEveryScreen()
    {
        SeedDatabase(repo =>
        {
            repo.Set(Day, RecordStatus.Done);
            repo.Set(Day.AddDays(-1), RecordStatus.Little);
            repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-01T00:00:00.000Z");
        });
        var p = Create();

        await p.Session.StartAsync();

        Assert.Equal(RecordStatus.Done, p.Home.TodayStatus);
        Assert.Equal(1, p.Calendar.DoneCount);
        Assert.Equal(1, p.Calendar.LittleCount);
        Assert.Equal(2, p.Heatmap.RecordedCount);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), p.Backup.LastBackupAt);
    }

    [Fact]
    public async Task StartAsync_IsIdempotent()
    {
        var p = Create();

        var first = p.Session.StartAsync();
        var second = p.Session.StartAsync();
        await first;

        Assert.Same(first, second);
        Assert.Same(first, p.Session.StartAsync());
    }

    [Fact]
    public async Task StartAsync_DeletesLeftoverBackupFilesInCache()
    {
        // 前回の共有の途中で終了したときの ZIP・作業ファイル（SPEC: 共有後または次回起動時に消す）
        Directory.CreateDirectory(_cacheDir);
        var leftoverZip = Path.Combine(_cacheDir, BackupFormat.FileNamePrefix + "20261126-120000" + BackupFormat.FileNameExtension);
        var leftoverWork = Path.Combine(_cacheDir, BackupExporter.WorkFilePrefix + "x.db3");
        var other = Path.Combine(_cacheDir, "other.txt");
        File.WriteAllText(leftoverZip, "zip");
        File.WriteAllText(leftoverWork, "work");
        File.WriteAllText(other, "keep");
        var p = Create();

        await p.Session.StartAsync();

        Assert.False(File.Exists(leftoverZip));
        Assert.False(File.Exists(leftoverWork));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public async Task StartAsync_WithoutCacheDirectory_StillReady()
    {
        var p = Create();

        await p.Session.StartAsync();

        Assert.False(Directory.Exists(_cacheDir));
        Assert.Equal(StartupState.Ready, p.Session.State);
    }

    [Fact]
    public async Task StartAsync_CorruptDatabase_FailsWithoutThrowingAndShowsStorageError()
    {
        Directory.CreateDirectory(_appData);
        File.WriteAllText(_dbPath, "not a database file at all, just text that is long enough to be a header");
        var p = Create();

        await p.Session.StartAsync();

        Assert.Equal(StartupState.Failed, p.Session.State);
        Assert.True(p.Session.IsStarted);
        Assert.True(p.Home.HasStorageError);
        Assert.True(p.Heatmap.HasStorageError);
        Assert.True(p.Backup.HasStorageError);
        // 壊れた DB を作り直さない（データを消さない）
        Assert.StartsWith("not a database", File.ReadAllText(_dbPath));
    }

    [Fact]
    public async Task StartAsync_NewerSchema_ReportsNewerSchemaAndKeepsDatabase()
    {
        SeedDatabase(repo => repo.Set(Day, RecordStatus.Done));
        SetUserVersion(RecordRepository.CurrentSchemaVersion + 1);
        var p = Create();

        await p.Session.StartAsync();

        Assert.Equal(StartupState.NewerSchema, p.Session.State);
        Assert.True(p.Home.HasStorageError);
        Assert.Equal(RecordStatus.None, p.Home.TodayStatus);
    }

    [Fact]
    public async Task StartAsync_StillCleansCacheWhenDatabaseFails()
    {
        Directory.CreateDirectory(_appData);
        File.WriteAllText(_dbPath, "not a database file at all, just text that is long enough to be a header");
        Directory.CreateDirectory(_cacheDir);
        var leftover = Path.Combine(_cacheDir, BackupExporter.WorkFilePrefix + "x.db3");
        File.WriteAllText(leftover, "work");
        var p = Create();

        await p.Session.StartAsync();

        Assert.False(File.Exists(leftover));
    }

    // ---- 読み直し ----

    [Fact]
    public void RefreshAll_BeforeStart_DoesNothing()
    {
        // 初期化前に画面が表示されても、未初期化の DB を読みにいって「保存の失敗」にしない
        var p = Create();

        Assert.False(p.Session.RefreshAll());

        Assert.False(p.Home.HasStorageError);
        Assert.False(p.Heatmap.HasStorageError);
        Assert.False(p.Backup.HasStorageError);
        Assert.False(File.Exists(_dbPath));
    }

    [Fact]
    public async Task RefreshAll_AfterStart_ReloadsEveryScreen()
    {
        var p = Create();
        await p.Session.StartAsync();
        // ほかの経路（復元など）で DB が変わった
        p.Repository.Set(Day, RecordStatus.Little);
        p.Repository.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T00:00:00.000Z");

        Assert.True(p.Session.RefreshAll());

        Assert.Equal(RecordStatus.Little, p.Home.TodayStatus);
        Assert.Equal(1, p.Calendar.LittleCount);
        Assert.Equal(1, p.Heatmap.LittleCount);
        Assert.NotNull(p.Backup.LastBackupAt);
    }

    // ---- 日付の変化・復帰 ----

    [Fact]
    public void RefreshIfDateChanged_BeforeStart_DoesNothing()
    {
        var p = Create();
        _clock.Advance(TimeSpan.FromDays(1));

        Assert.False(p.Session.RefreshIfDateChanged());

        Assert.Equal(Day, p.Home.Today);
        Assert.False(File.Exists(_dbPath));
    }

    [Fact]
    public async Task RefreshIfDateChanged_SameDay_ReturnsFalseAndDoesNotReload()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Repository.Set(Day, RecordStatus.Done); // 画面を通さずに変えた（同じ日なら読み直さない）
        _clock.Advance(TimeSpan.FromHours(1));

        Assert.False(p.Session.RefreshIfDateChanged());

        Assert.Equal(RecordStatus.None, p.Home.TodayStatus);
        Assert.Equal(0, p.Heatmap.DoneCount);
    }

    [Fact]
    public async Task RefreshIfDateChanged_NextDay_UpdatesEveryDateScreen()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Home.RecordDoneCommand.Execute(null);
        // 開いたまま 0 時を過ぎた
        _clock.Set(new DateTimeOffset(2026, 11, 28, 0, 0, 1, TimeSpan.FromHours(9)));

        Assert.True(p.Session.RefreshIfDateChanged());

        var next = Day.AddDays(1);
        Assert.Equal(next, p.Home.Today);
        Assert.Equal(RecordStatus.None, p.Home.TodayStatus);
        Assert.Equal(1, p.Home.DaysSinceLast);
        Assert.Equal(next, p.Calendar.Today);
        Assert.Equal(next, p.Heatmap.Today);
        Assert.Equal(1, p.Heatmap.DoneCount);
    }

    [Fact]
    public async Task RefreshIfDateChanged_NewMonth_MovesCalendarToNewMonth()
    {
        var p = Create();
        await p.Session.StartAsync();
        _clock.Set(new DateTimeOffset(2026, 12, 1, 0, 0, 5, TimeSpan.FromHours(9)));

        Assert.True(p.Session.RefreshIfDateChanged());

        Assert.Equal(12, p.Calendar.Calendar.Month);
        Assert.True(p.Calendar.IsCurrentMonth);
    }

    [Fact]
    public async Task RefreshIfDateChanged_NextDay_UpdatesBackupReminder()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Repository.SetMeta(MetaKeys.LastBackupAt, "2026-11-26T00:00:00.000Z");
        p.Session.RefreshAll();
        Assert.False(p.Backup.ShouldRemind);
        // 記録はあるがバックアップから日が経った（30日後）
        p.Repository.Set(Day, RecordStatus.Done);
        _clock.Advance(TimeSpan.FromDays(40));

        Assert.True(p.Session.RefreshIfDateChanged());

        Assert.True(p.Backup.ShouldRemind);
    }

    [Fact]
    public async Task Resume_AfterStart_ReloadsEveryScreenWithTodaysDate()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Repository.Set(Day.AddDays(2), RecordStatus.Little);
        _clock.Advance(TimeSpan.FromDays(2));

        Assert.True(p.Session.Resume());

        Assert.Equal(Day.AddDays(2), p.Home.Today);
        Assert.Equal(RecordStatus.Little, p.Home.TodayStatus);
        Assert.Equal(Day.AddDays(2), p.Calendar.Today);
        Assert.Equal(1, p.Heatmap.LittleCount);
    }

    [Fact]
    public async Task Resume_IntoNewMonth_MovesCalendarFromCurrentMonth()
    {
        // 今月を表示したまま中断し、翌月に復帰したら新しい今月を表示する
        var p = Create();
        await p.Session.StartAsync();
        _clock.Set(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(9)));

        Assert.True(p.Session.Resume());

        Assert.Equal(12, p.Calendar.Calendar.Month);
        Assert.True(p.Calendar.IsCurrentMonth);
    }

    [Fact]
    public async Task Resume_IntoNewMonth_KeepsPastMonthTheUserChose()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Calendar.PreviousMonthCommand.Execute(null);
        _clock.Set(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(9)));

        Assert.True(p.Session.Resume());

        Assert.Equal(10, p.Calendar.Calendar.Month);
    }

    [Fact]
    public async Task Resume_SameDay_ReloadsChangedRecords()
    {
        var p = Create();
        await p.Session.StartAsync();
        p.Repository.Set(Day, RecordStatus.Done);

        Assert.True(p.Session.Resume());

        Assert.Equal(RecordStatus.Done, p.Home.TodayStatus);
        Assert.Equal(1, p.Calendar.DoneCount);
    }

    [Fact]
    public void Resume_BeforeStart_DoesNothing()
    {
        var p = Create();

        Assert.False(p.Session.Resume());

        Assert.False(p.Home.HasStorageError);
        Assert.False(File.Exists(_dbPath));
    }

    [Fact]
    public void NextDateCheckDelay_FollowsClock()
    {
        var p = Create();
        _clock.Set(new DateTimeOffset(2026, 11, 27, 23, 59, 30, TimeSpan.FromHours(9)));
        Assert.Equal(TimeSpan.FromSeconds(31), p.Session.NextDateCheckDelay);

        _clock.Set(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.FromHours(9)));
        Assert.Equal(DateChangeSchedule.MaxInterval, p.Session.NextDateCheckDelay);
    }

    // ---- 画面どうしの同期 ----

    [Fact]
    public async Task Constructor_WiresSync_HomeRecordUpdatesCalendarAndHeatmap()
    {
        var p = Create();
        await p.Session.StartAsync();

        p.Home.RecordDoneCommand.Execute(null);

        Assert.Equal(1, p.Calendar.DoneCount);
        Assert.Equal(1, p.Heatmap.DoneCount);
    }

    [Fact]
    public async Task Constructor_WiresSync_CalendarEditUpdatesHomeAndHeatmap()
    {
        var p = Create();
        await p.Session.StartAsync();

        p.Calendar.SetStatus(Day, RecordStatus.Little);

        Assert.Equal(RecordStatus.Little, p.Home.TodayStatus);
        Assert.Equal(1, p.Heatmap.LittleCount);
    }

    [Fact]
    public async Task Dispose_UnwiresSync()
    {
        var p = Create();
        await p.Session.StartAsync();

        p.Session.Dispose();
        p.Home.RecordDoneCommand.Execute(null);

        Assert.Equal(0, p.Calendar.DoneCount);
        Assert.Equal(0, p.Heatmap.DoneCount);
        p.Session.Dispose(); // 2回呼んでもよい
    }
}
