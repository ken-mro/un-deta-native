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
/// バックアップ画面の ViewModel のうち、PWA 版のバックアップ文字列の読み込み（SPEC「PWA 版からの引っ越し」）:
/// デコード → エラーメッセージ → 以降は ZIP の復元と同じ流れ（内容の確認 → 上書き／統合 → 衝突の確認 → 自動退避 → 適用）。
/// 文字列は reference/pwa/backup-string-vectors.json のテストベクタから取る。
/// </summary>
public sealed class BackupViewModelPwaStringTests : IDisposable
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private const int OverwriteIndex = 0;
    private const int MergeIndex = 1;
    private const int PreferIncomingIndex = 0;
    private const int PreferCurrentIndex = 1;

    // テストベクタ（backup-string-vectors.json）
    private const string Empty = "1";
    private const string OneDone = "1AE1QARw"; // 2024-03-10: 出た
    private const string OneLittle = "1AE1QAxI"; // 2024-03-10: ちょっと出た
    private const string MixedGaps = "1AE0JwQAAAAAAAAAAAAAAAAAABABAJQ"; // 2023-12-30 出た, 2024-01-02 ちょっと, 2024-02-29 出た, 2024-03-10 出た
    private const string Legacy = "1AE1QObQ"; // 2024-03-10: 1, 2024-03-11: 2（旧「出てない」）, 2024-03-12: 3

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

    public BackupViewModelPwaStringTests()
    {
        _dbPath = _dir.File("undeta.db3");
        _cacheDir = _dir.File("cache");
        _appData = _dir.File("appdata");
        _repo = new RecordRepository(_dbPath, _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private string SafetyPath => BackupRestorer.SafetyBackupPathFor(_appData);

    private BackupViewModel CreateLoaded(IDialogService? dialogs = null, IFilePickerService? picker = null)
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _appData);
        var vm = new BackupViewModel(_repo, _clock, exporter, restorer, _share, picker ?? _picker, dialogs ?? _dialogs, _cacheDir, Texts, Tokyo);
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

    private static void CorruptDatabase(string path) =>
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

    // ---- 文言・初期状態 ----

    [Fact]
    public void Texts_MissingPwaStringText_IsRejected()
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _appData);

        Assert.ThrowsAny<ArgumentException>(() =>
            new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts with { PwaStringInvalid = null! }));
    }

    [Fact]
    public void PwaBackupText_IsInitiallyEmpty()
    {
        var vm = CreateLoaded();

        Assert.Equal("", vm.PwaBackupText);
        Assert.True(vm.ImportPwaStringCommand.CanExecute(null));
    }

    [Fact]
    public void PwaBackupText_RaisesPropertyChanged()
    {
        var vm = CreateLoaded();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.PwaBackupText = OneDone;

        Assert.Contains(nameof(BackupViewModel.PwaBackupText), changed);
    }

    [Fact]
    public void PwaBackupText_NullBecomesEmpty()
    {
        var vm = CreateLoaded();

        vm.PwaBackupText = null!;

        Assert.Equal("", vm.PwaBackupText);
    }

    // ---- デコードの失敗 ----

    [Theory]
    [InlineData("", "Empty")]
    [InlineData(" \n\t ", "Empty")]
    [InlineData("1AE1Q!Rw", "Malformed")]
    [InlineData("1AE", "Malformed")]
    [InlineData("2AE1QARw", "UnknownVersion")]
    [InlineData("1AE1QBRw", "Checksum")]
    public async Task Import_InvalidString_ShowsMatchingMessageAndChangesNothing(string input, string expectedError)
    {
        Seed(("2026-11-01", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = input;
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "pwa-invalid:" + expectedError, "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Empty(_dialogs.Choices);
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Equal(0, changed);
        Assert.Equal(input, vm.PwaBackupText); // 直せるよう入力は残す
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Import_TooLong_ShowsTooLongMessage()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = "1" + new string('A', PwaBackupString.MaxInputLength);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal("pwa-invalid:TooLong", Assert.Single(_dialogs.Alerts).Message);
        Assert.Empty(_dialogs.Choices);
    }

    [Fact]
    public async Task Import_InvalidAlert_DoesNotContainInput()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = "1AE1QBRw";

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        var alert = Assert.Single(_dialogs.Alerts);
        Assert.DoesNotContain("1AE1Q", alert.Title + alert.Message + alert.Ok);
    }

    [Fact]
    public async Task Import_DoesNotUsePickerOrCacheDirectory()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Empty(_picker.Titles);
        Assert.False(Directory.Exists(_cacheDir) && Directory.EnumerateFileSystemEntries(_cacheDir).Any());
    }

    // ---- 内容の確認 ----

    [Fact]
    public async Task Import_ShowsSummaryWithOverwriteAndMergeChoices()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = MixedGaps;
        _dialogs.EnqueueChoice(null);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        var choice = Assert.Single(_dialogs.Choices);
        Assert.Equal("summary:4:2023-12-30:2024-03-10", choice.Title);
        Assert.Equal("cancel", choice.Cancel);
        Assert.Equal(["overwrite", "merge"], choice.Options);
        Assert.Equal(OverwriteIndex, choice.DestructiveIndex);
    }

    [Fact]
    public async Task Import_AcceptsWhitespaceAndLineBreaksInPastedText()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = "  1AE1\r\nQARw\n ";
        _dialogs.EnqueueChoice(null);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.Alerts);
        Assert.Equal("summary:1:2024-03-10:2024-03-10", Assert.Single(_dialogs.Choices).Title);
    }

    [Fact]
    public async Task Import_LegacyNotYetValue_IsDropped()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = Legacy;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal("summary:2:2024-03-10:2024-03-12", _dialogs.Choices[0].Title);
        Assert.Equal(R(("2024-03-10", Done), ("2024-03-12", Little)), _repo.GetAll());
    }

    [Fact]
    public async Task Import_EmptyData_SummaryHasNoDates()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = Empty;
        _dialogs.EnqueueChoice(null);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal("summary:0:-:-", Assert.Single(_dialogs.Choices).Title);
    }

    [Fact]
    public async Task Import_SummaryCanceled_ChangesNothingAndKeepsText()
    {
        Seed(("2026-11-01", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(null);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Empty(_dialogs.Alerts);
        Assert.Equal(0, changed);
        Assert.Equal(OneDone, vm.PwaBackupText);
        Assert.False(_dialogs.HasPendingAnswers);
        Assert.False(vm.IsBusy);
    }

    // ---- 上書き ----

    [Fact]
    public async Task Import_Overwrite_ReplacesRecordsAfterSavingSafetyBackup()
    {
        Seed(("2026-11-01", Done), ("2026-11-02", Little));
        var vm = CreateLoaded();
        vm.PwaBackupText = MixedGaps;
        _dialogs.EnqueueChoice(OverwriteIndex);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(
            R(("2023-12-30", Done), ("2024-01-02", Little), ("2024-02-29", Done), ("2024-03-10", Done)),
            _repo.GetAll());
        Assert.True(File.Exists(SafetyPath));
        Assert.Equal(new DialogAlert("restored-title", "restored", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Single(_dialogs.Choices); // 上書きでは衝突の確認をしない
        Assert.Equal(1, changed);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Import_Success_ClearsText()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal("", vm.PwaBackupText);
    }

    [Fact]
    public async Task Import_Overwrite_WithEmptyData_ClearsRecords()
    {
        Seed(("2026-11-01", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = Empty;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Empty(_repo.GetAll());
        Assert.True(File.Exists(SafetyPath));
    }

    [Fact]
    public async Task Import_DoesNotChangeLastBackupAt()
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T00:00:00.000Z");
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal("2026-11-20T00:00:00.000Z", _repo.GetMeta(MetaKeys.LastBackupAt));
    }

    // ---- 統合 ----

    [Fact]
    public async Task Import_Merge_WithoutConflicts_MergesWithoutAsking()
    {
        Seed(("2026-11-01", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = OneLittle;
        _dialogs.EnqueueChoice(MergeIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(R(("2024-03-10", Little), ("2026-11-01", Done)), _repo.GetAll());
        Assert.Single(_dialogs.Choices);
        Assert.Equal("restored", Assert.Single(_dialogs.Alerts).Message);
        Assert.True(File.Exists(SafetyPath));
    }

    [Fact]
    public async Task Import_Merge_WithConflicts_AsksWithCount()
    {
        Seed(("2024-01-02", Done), ("2024-03-10", Little), ("2024-02-29", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = MixedGaps;
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(null);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(2, _dialogs.Choices.Count);
        var conflict = _dialogs.Choices[1];
        Assert.Equal("conflicts:2", conflict.Title); // 2024-02-29 は同じ状態なので衝突ではない
        Assert.Equal(["prefer-incoming", "prefer-current"], conflict.Options);
        Assert.Null(conflict.DestructiveIndex);
    }

    [Fact]
    public async Task Import_Merge_PreferIncoming()
    {
        Seed(("2024-03-10", Little), ("2026-11-01", Done));
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(PreferIncomingIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(R(("2024-03-10", Done), ("2026-11-01", Done)), _repo.GetAll());
        Assert.Equal("restored", Assert.Single(_dialogs.Alerts).Message);
        Assert.Equal("", vm.PwaBackupText);
    }

    [Fact]
    public async Task Import_Merge_PreferCurrent()
    {
        Seed(("2024-03-10", Little));
        var vm = CreateLoaded();
        vm.PwaBackupText = MixedGaps;
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(PreferCurrentIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(
            R(("2023-12-30", Done), ("2024-01-02", Little), ("2024-02-29", Done), ("2024-03-10", Little)),
            _repo.GetAll());
    }

    [Fact]
    public async Task Import_Merge_ConflictCanceled_ChangesNothing()
    {
        Seed(("2024-03-10", Little));
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(MergeIndex);
        _dialogs.EnqueueChoice(null);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(R(("2024-03-10", Little)), _repo.GetAll());
        Assert.False(File.Exists(SafetyPath));
        Assert.Empty(_dialogs.Alerts);
        Assert.Equal(0, changed);
        Assert.Equal(OneDone, vm.PwaBackupText);
    }

    // ---- 失敗 ----

    [Fact]
    public async Task Import_SafetyBackupFailure_ShowsMessageAndKeepsText()
    {
        Seed(("2026-11-01", Done));
        Directory.CreateDirectory(_appData);
        File.WriteAllText(Path.Combine(_appData, BackupRestorer.SafetyBackupDirectoryName), "not a directory");
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(OverwriteIndex);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "safety-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Equal(R(("2026-11-01", Done)), _repo.GetAll());
        Assert.Equal(0, changed);
        Assert.Equal(OneDone, vm.PwaBackupText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Import_Merge_StorageFailure_ShowsRestoreFailed()
    {
        var vm = CreateLoaded();
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(MergeIndex);
        CorruptDatabase(_dbPath);
        var changed = 0;
        vm.RecordsChanged += (_, _) => changed++;

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(new DialogAlert("error-title", "restore-failed", "ok"), Assert.Single(_dialogs.Alerts));
        Assert.Equal(0, changed);
        Assert.False(vm.IsBusy);
    }

    // ---- 処理中 ----

    [Fact]
    public async Task Import_WhileBusy_CommandsCannotRun()
    {
        var gate = new TaskCompletionSource<int?>();
        var vm = CreateLoaded(dialogs: new GatedDialogs(gate.Task));
        vm.PwaBackupText = OneDone;

        var running = vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        Assert.False(vm.ImportPwaStringCommand.CanExecute(null));
        Assert.False(vm.RestoreCommand.CanExecute(null));
        Assert.False(vm.ExportCommand.CanExecute(null));
        Assert.False(vm.DismissReminderCommand.CanExecute(null));

        gate.SetResult(null);
        await running;

        Assert.False(vm.IsBusy);
        Assert.True(vm.ImportPwaStringCommand.CanExecute(null));
    }

    [Fact]
    public async Task Restore_WhileBusy_ImportCannotRun()
    {
        var gate = new TaskCompletionSource<PickedFile?>();
        var vm = CreateLoaded(picker: new GatedPicker(gate.Task));

        var running = vm.RestoreCommand.ExecuteAsync(null);
        Assert.False(vm.ImportPwaStringCommand.CanExecute(null));

        gate.SetResult(null);
        await running;
        Assert.True(vm.ImportPwaStringCommand.CanExecute(null));
    }

    // ---- ほかの画面への通知 ----

    [Fact]
    public async Task Import_RefreshesSyncedScreens()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        var calendar = new CalendarViewModel(_repo, _clock, new FakeDaySheetService(), new FakeMotionPreferences(), DayRecordSheetViewModelTests.Texts);
        var heatmap = new HeatmapViewModel(_repo, _clock, new HeatmapTexts((y, d, l) => $"{y}:{d}/{l}"));
        home.Refresh();
        calendar.Refresh();
        heatmap.Refresh();
        Seed(("2026-11-27", Done));
        var vm = CreateLoaded();
        using var s1 = home.SyncWith(vm);
        using var s2 = calendar.SyncWith(vm);
        using var s3 = heatmap.SyncWith(vm);
        vm.PwaBackupText = OneDone;
        _dialogs.EnqueueChoice(OverwriteIndex);

        await vm.ImportPwaStringCommand.ExecuteAsync(null);

        Assert.Equal(RecordStatus.None, home.TodayStatus); // 上書きで今日の記録はなくなった
        Assert.Equal(0, calendar.DoneCount);
        Assert.Equal(0, heatmap.DoneCount);
    }

    private sealed class GatedDialogs(Task<int?> choice) : IDialogService
    {
        public Task AlertAsync(string title, string message, string ok) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) => Task.FromResult(false);

        public Task<int?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, int? destructiveIndex = null) => choice;
    }

    private sealed class GatedPicker(Task<PickedFile?> result) : IFilePickerService
    {
        public Task<PickedFile?> PickBackupFileAsync(string title) => result;
    }
}
