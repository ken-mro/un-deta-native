using System.IO.Compression;
using System.Text;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Services;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// バックアップ画面の ViewModel のうち、ZIP からの復元（SPEC「バックアップ」の復元）:
/// 選択 → 検証 → 内容の確認 → 上書き／統合 → 衝突の確認 → 自動退避 → 適用、
/// 検証エラー・退避失敗のメッセージ、ほかの画面への通知。
/// </summary>
public sealed class BackupViewModelRestoreTests : IDisposable
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private const int OverwriteIndex = 0;
    private const int MergeIndex = 1;
    private const int PreferIncomingIndex = 0;
    private const int PreferCurrentIndex = 1;

    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.CreateCustomTimeZone("test-jst", TimeSpan.FromHours(9), "JST", "JST");
    private static readonly BackupTexts Texts = TestBackupTexts.Default;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeFileShareService _share = new();
    private readonly FakeFilePickerService _picker = new();
    private readonly string _dbPath;
    private readonly string _cacheDir;
    private readonly string _appData;
    private readonly RecordRepository _repo;

    public BackupViewModelRestoreTests()
    {
        _dbPath = _dir.File("undeta.db3");
        _cacheDir = _dir.File("cache");
        _appData = _dir.File("appdata");
        _repo = new RecordRepository(_dbPath, _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private string SafetyPath => BackupRestorer.SafetyBackupPathFor(_appData);

    private BackupViewModel CreateLoaded(IFilePickerService? picker = null)
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _appData);
        var vm = new BackupViewModel(_repo, _clock, exporter, restorer, _share, picker ?? _picker, _dialogs, _cacheDir, Texts, Tokyo);
        vm.Refresh();
        return vm;
    }

    private void Seed(params (string Date, RecordStatus Status)[] records)
    {
        foreach (var (date, status) in records)
        {
            _repo.Set(DateKey.Parse(date), status);
        }
    }

    private static Dictionary<string, RecordStatus> R(params (string Date, RecordStatus Status)[] records) =>
        records.ToDictionary(r => r.Date, r => r.Status, StringComparer.Ordinal);

    /// <summary>別の DB に記録を入れて、書き出しと同じ形式のバックアップ ZIP のバイト列を作る。</summary>
    private byte[] MakeBackup(params (string Date, RecordStatus Status)[] records)
    {
        var other = _dir.File("source-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(other);
        var repo = new RecordRepository(Path.Combine(other, "undeta.db3"), _clock);
        repo.Initialize();
        foreach (var (date, status) in records)
        {
            repo.Set(DateKey.Parse(date), status);
        }
        var result = new BackupExporter(repo, _clock, "1.0.0").WriteTo(Path.Combine(other, "backup.zip"));
        return File.ReadAllBytes(result.FilePath);
    }

    private void EnqueueBackup(params (string Date, RecordStatus Status)[] records) =>
        _picker.EnqueueFile(FakeFilePickerService.FromBytes("backup.zip", MakeBackup(records)));

    private static byte[] MakeZip(params (string Name, byte[] Data)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in entries)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(data);
            }
        }
        return buffer.ToArray();
    }

    private static void CorruptDatabase(string path) =>
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

    private string[] CacheFiles() =>
        Directory.Exists(_cacheDir) ? Directory.GetFiles(_cacheDir, "*", SearchOption.AllDirectories) : [];

    // ---- 文言 ----

    [Fact]
    public void Texts_MissingRestoreText_IsRejected()
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _appData);
        var broken = Texts with { Overwrite = "" };

        Assert.ThrowsAny<ArgumentException>(() =>
            new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, broken));
        Assert.ThrowsAny<ArgumentException>(() =>
            new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts with { ValidationFailed = null! }));
        Assert.ThrowsAny<ArgumentException>(() =>
            new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts with { RestoreSummary = null! }));
        Assert.ThrowsAny<ArgumentException>(() =>
            new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts with { ConflictSummary = null! }));
    }

    // ---- 選択 ----

    [Fact]
    public async Task Restore_PickCanceled_DoesNothing()
    {
        Seed(("2026-11-01", Done));
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(["pick-title"], _picker.Titles);
        Assert.Empty(_dialogs.Alerts);
        Assert.Empty(_dialogs.Choices);
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Restore_PickerThrows_ShowsOpenFailed()
    {
        var vm = CreateLoaded(new ThrowingPicker(new InvalidOperationException("picker unavailable")));

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "open-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Restore_FileCannotBeOpened_ShowsOpenFailed()
    {
        Seed(("2026-11-01", Done));
        _picker.EnqueueFile(new PickedFile("backup.zip", () => Task.FromException<Stream>(new IOException("gone"))));
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "open-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Empty(_dialogs.Choices);
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
    }

    [Fact]
    public async Task Restore_DisposesPickedStream()
    {
        var stream = new TrackingStream(MakeBackup(("2026-11-01", Done)));
        _picker.EnqueueFile(new PickedFile("backup.zip", () => Task.FromResult<Stream>(stream)));
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.True(stream.IsDisposed);
    }

    // ---- 検証 ----

    [Fact]
    public async Task Restore_NotZip_ShowsValidationMessageAndChangesNothing()
    {
        Seed(("2026-11-01", Done));
        _picker.EnqueueFile(FakeFilePickerService.FromBytes("backup.zip", Encoding.UTF8.GetBytes("this is not a zip file")));
        var vm = CreateLoaded();
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "invalid:NotZip", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Empty(_dialogs.Choices);
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Equal(0, changed);
        Assert.Empty(CacheFiles());
    }

    [Fact]
    public async Task Restore_UnexpectedEntries_ShowsMatchingValidationMessage()
    {
        var zip = MakeZip(("manifest.json", "{}"u8.ToArray()), ("undeta.db3", [1, 2, 3]), ("extra.txt", [4]));
        _picker.EnqueueFile(FakeFilePickerService.FromBytes("backup.zip", zip));
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal("invalid:UnexpectedEntries", Assert.Single(_dialogs.Alerts).Message);
        Assert.Empty(CacheFiles());
    }

    [Fact]
    public async Task Restore_ValidationAlert_DoesNotContainRecordDates()
    {
        Seed(("2026-11-01", Done));
        _picker.EnqueueFile(FakeFilePickerService.FromBytes("2026-11-01.zip", Encoding.UTF8.GetBytes("2026-11-01")));
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        var alert = Assert.Single(_dialogs.Alerts);
        Assert.DoesNotContain("2026", alert.Title + alert.Message + alert.Ok);
    }

    // ---- 内容の確認 ----

    [Fact]
    public async Task Restore_ShowsSummaryWithOverwriteAndMergeChoices()
    {
        EnqueueBackup(("2026-11-03", Little), ("2026-11-01", Done), ("2026-11-02", Done));
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        var choice = Assert.Single(_dialogs.Choices);
        Assert.Equal("summary:3:2026-11-01:2026-11-03", choice.Title);
        Assert.Equal("cancel", choice.Cancel);
        Assert.Equal(["overwrite", "merge"], choice.Options);
        Assert.Equal(OverwriteIndex, choice.DestructiveIndex); // 上書きは今の記録を消すので目立たせる
    }

    [Fact]
    public async Task Restore_SummaryCanceled_ChangesNothing()
    {
        Seed(("2026-11-01", Done));
        EnqueueBackup(("2026-11-02", Done));
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Empty(_dialogs.Alerts);
        Assert.Equal(0, changed);
        Assert.Empty(CacheFiles());
        Assert.False(_dialogs.HasPendingAnswers);
    }

    [Fact]
    public async Task Restore_EmptyBackup_SummaryHasNoDates()
    {
        EnqueueBackup();
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal("summary:0:-:-", Assert.Single(_dialogs.Choices).Title);
    }

    // ---- 上書き ----

    [Fact]
    public async Task Restore_Overwrite_ReplacesRecordsAfterSavingSafetyBackup()
    {
        Seed(("2026-11-01", Done), ("2026-11-02", Little));
        EnqueueBackup(("2026-11-02", Done), ("2026-11-05", Little));
        _dialogs.EnqueueChoice(OverwriteIndex);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-02", Done), ("2026-11-05", Little)), _repo.GetAll());
        // 退避は適用前の記録
        var safety = BackupReader.Load(SafetyPath, _dir.File("work"));
        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), safety.Records);
        Assert.Equal(new DialogAlert("restored-title", "restored", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Single(_dialogs.Choices); // 上書きでは衝突の確認をしない
        Assert.False(_dialogs.HasPendingAnswers);
        Assert.Empty(CacheFiles());
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Restore_Overwrite_WithEmptyBackup_ClearsRecords()
    {
        Seed(("2026-11-01", Done));
        EnqueueBackup();
        _dialogs.EnqueueChoice(OverwriteIndex);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Empty(_repo.GetAll());
        Assert.True(File.Exists(SafetyPath));
    }

    [Fact]
    public async Task Restore_RaisesRecordsChangedOnce()
    {
        EnqueueBackup(("2026-11-02", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);
        var vm = CreateLoaded();
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task Restore_DoesNotChangeLastBackupAtButReloadsReminder()
    {
        // 記録なし → 催促なし。30日以上前の記録を復元すると、最後のバックアップがないので催促が出る
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");
        var vm = CreateLoaded();
        Assert.False(vm.ShouldRemind);
        EnqueueBackup(("2026-09-01", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal("2026-10-01T00:00:00.000Z", _repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), vm.LastBackupAt);
        Assert.True(vm.ShouldRemind);
    }

    // ---- 統合 ----

    [Fact]
    public async Task Restore_Merge_WithoutConflicts_MergesWithoutAsking()
    {
        Seed(("2026-11-01", Done), ("2026-11-02", Little));
        EnqueueBackup(("2026-11-02", Little), ("2026-11-03", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Done)), _repo.GetAll());
        Assert.Single(_dialogs.Choices);
        Assert.Equal("restored", Assert.Single(_dialogs.Alerts).Message);
        Assert.True(File.Exists(SafetyPath));
    }

    [Fact]
    public async Task Restore_Merge_WithConflicts_AsksWithCount()
    {
        Seed(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Done));
        EnqueueBackup(("2026-11-01", Little), ("2026-11-02", Done), ("2026-11-03", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(2, _dialogs.Choices.Count);
        var conflict = _dialogs.Choices[1];
        Assert.Equal("conflicts:2", conflict.Title);
        Assert.Equal("cancel", conflict.Cancel);
        Assert.Equal(["prefer-incoming", "prefer-current"], conflict.Options);
        Assert.Null(conflict.DestructiveIndex);
    }

    [Fact]
    public async Task Restore_Merge_PreferIncoming()
    {
        Seed(("2026-11-01", Done), ("2026-11-04", Done));
        EnqueueBackup(("2026-11-01", Little), ("2026-11-05", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(PreferIncomingIndex);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Little), ("2026-11-04", Done), ("2026-11-05", Done)), _repo.GetAll());
        Assert.Equal("restored", Assert.Single(_dialogs.Alerts).Message);
    }

    [Fact]
    public async Task Restore_Merge_PreferCurrent()
    {
        Seed(("2026-11-01", Done), ("2026-11-04", Done));
        EnqueueBackup(("2026-11-01", Little), ("2026-11-05", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(PreferCurrentIndex);
        var vm = CreateLoaded();

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-04", Done), ("2026-11-05", Done)), _repo.GetAll());
    }

    [Fact]
    public async Task Restore_Merge_ConflictCanceled_ChangesNothing()
    {
        Seed(("2026-11-01", Done));
        EnqueueBackup(("2026-11-01", Little), ("2026-11-05", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(null);
        var vm = CreateLoaded();
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Empty(_dialogs.Alerts);
        Assert.Equal(0, changed);
        Assert.False(vm.IsBusy);
    }

    // ---- 失敗 ----

    [Fact]
    public async Task Restore_SafetyBackupFailure_ShowsMessageAndChangesNothing()
    {
        Seed(("2026-11-01", Done));
        Directory.CreateDirectory(_appData);
        File.WriteAllText(Path.Combine(_appData, BackupRestorer.SafetyBackupDirectoryName), "not a directory");
        EnqueueBackup(("2026-11-02", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);
        var vm = CreateLoaded();
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "safety-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.Equal(0, changed);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Restore_Merge_StorageFailure_ShowsRestoreFailed()
    {
        EnqueueBackup(("2026-11-02", Done));
        _dialogs.EnqueueChoice(MergeIndex);
        var vm = CreateLoaded();
        CorruptDatabase(_dbPath);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "restore-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Equal(0, changed);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Restore_UninitializedRepository_ShowsFailureWithoutThrowing()
    {
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var exporter = new BackupExporter(uninitialized, _clock, "1.0.0");
        var restorer = new BackupRestorer(uninitialized, exporter, _appData);
        var vm = new BackupViewModel(uninitialized, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts, Tokyo);
        EnqueueBackup(("2026-11-02", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.RestoreCommand.ExecuteAsync(null);

        var alert = Assert.Single(_dialogs.Alerts);
        Assert.Equal("error-title", alert.Title);
        Assert.Contains(alert.Message, new[] { "safety-failed", "restore-failed" });
    }

    // ---- 処理中 ----

    [Fact]
    public async Task Restore_WhileBusy_CommandsCannotRun()
    {
        var gate = new TaskCompletionSource<PickedFile?>();
        var vm = CreateLoaded(new GatedPicker(gate.Task));

        var running = vm.RestoreCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        Assert.False(vm.RestoreCommand.CanExecute(null));
        Assert.False(vm.ExportCommand.CanExecute(null));
        Assert.False(vm.DismissReminderCommand.CanExecute(null));

        gate.SetResult(null);
        await running;

        Assert.False(vm.IsBusy);
        Assert.True(vm.RestoreCommand.CanExecute(null));
        Assert.True(vm.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Export_WhileBusy_RestoreCannotRun()
    {
        var gate = new TaskCompletionSource();
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var gated = new BackupViewModel(
            _repo, _clock, exporter, new BackupRestorer(_repo, exporter, _appData),
            new GatedShare(gate.Task), _picker, _dialogs, _cacheDir, Texts, Tokyo);

        var running = gated.ExportCommand.ExecuteAsync(null);
        Assert.False(gated.RestoreCommand.CanExecute(null));

        gate.SetResult();
        await running;
        Assert.True(gated.RestoreCommand.CanExecute(null));
    }

    // ---- ほかの画面への通知 ----

    [Fact]
    public async Task Restore_RefreshesSyncedScreens()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        home.Refresh();
        calendar.Refresh();
        heatmap.Refresh();
        var vm = CreateLoaded();
        using var s1 = home.SyncWith(vm);
        using var s2 = calendar.SyncWith(vm);
        using var s3 = heatmap.SyncWith(vm);
        EnqueueBackup(("2026-11-27", Little), ("2026-11-20", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(Little, home.TodayStatus);
        Assert.Equal(1, calendar.DoneCount);
        Assert.Equal(1, calendar.LittleCount);
        Assert.Equal(1, heatmap.DoneCount);
        Assert.Equal(1, heatmap.LittleCount);
    }

    [Fact]
    public async Task Restore_RemovingOldYears_ClampsHeatmapYear()
    {
        // SPEC 5: 復元で古い年の記録がなくなったら、ヒートマップの表示中の年を戻れる範囲に詰める
        _repo.Set(new DateOnly(2024, 6, 1), Done);
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        heatmap.Refresh();
        heatmap.PreviousYearCommand.Execute(null);
        heatmap.PreviousYearCommand.Execute(null);
        Assert.Equal(2024, heatmap.Year);
        var vm = CreateLoaded();
        using var sync = heatmap.SyncWith(vm);
        EnqueueBackup(("2025-03-01", Little), ("2026-11-20", Done));
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(2025, heatmap.MinYear);
        Assert.Equal(2025, heatmap.Year);
        Assert.Equal(1, heatmap.LittleCount);
        Assert.False(heatmap.CanGoPrevious);
    }

    [Fact]
    public async Task Restore_AfterSyncDisposed_DoesNotRefreshScreens()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        home.Refresh();
        calendar.Refresh();
        heatmap.Refresh();
        var vm = CreateLoaded();
        home.SyncWith(vm).Dispose();
        calendar.SyncWith(vm).Dispose();
        heatmap.SyncWith(vm).Dispose();
        EnqueueBackup(("2026-11-27", Little));
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(RecordStatus.None, home.TodayStatus);
        Assert.Equal(0, calendar.LittleCount);
        Assert.Equal(0, heatmap.LittleCount);
    }

    [Fact]
    public void SyncWith_RejectsNull()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));

        Assert.Throws<ArgumentNullException>(() => home.SyncWith((BackupViewModel)null!));
        Assert.Throws<ArgumentNullException>(() => calendar.SyncWith((BackupViewModel)null!));
        Assert.Throws<ArgumentNullException>(() => heatmap.SyncWith((BackupViewModel)null!));
    }

    private sealed class ThrowingPicker(Exception error) : IFilePickerService
    {
        public Task<PickedFile?> PickBackupFileAsync(string title) => Task.FromException<PickedFile?>(error);
    }

    private sealed class GatedPicker(Task<PickedFile?> result) : IFilePickerService
    {
        public Task<PickedFile?> PickBackupFileAsync(string title) => result;
    }

    private sealed class GatedShare(Task gate) : IFileShareService
    {
        public Task ShareFileAsync(string title, string filePath, string contentType) => gate;
    }

    /// <summary>Dispose されたかを記録するストリーム。</summary>
    private sealed class TrackingStream(byte[] data) : MemoryStream(data, writable: false)
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }
}
