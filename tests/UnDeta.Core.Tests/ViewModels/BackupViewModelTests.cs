using System.ComponentModel;
using System.IO.Compression;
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
/// バックアップ画面の ViewModel（SPEC「バックアップ」）のうち、書き出し（作成 → 共有 → 一時ファイルの削除）、
/// 最終バックアップ日時の表示と更新、催促の表示と「あとで」、処理中の二重実行防止。
/// </summary>
public sealed class BackupViewModelTests : IDisposable
{
    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.CreateCustomTimeZone("test-jst", TimeSpan.FromHours(9), "JST", "JST");

    private static readonly BackupTexts Texts = TestBackupTexts.Default;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeFileShareService _share = new();
    private readonly FakeFilePickerService _picker = new();
    private readonly string _dbPath;
    private readonly string _cacheDir;
    private readonly RecordRepository _repo;

    public BackupViewModelTests()
    {
        _dbPath = _dir.File("undeta.db3");
        _cacheDir = _dir.File("cache");
        _repo = new RecordRepository(_dbPath, _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private BackupViewModel Create(RecordRepository? repo = null, IFileShareService? share = null)
    {
        var r = repo ?? _repo;
        var exporter = new BackupExporter(r, _clock, "1.0.0");
        var restorer = new BackupRestorer(r, exporter, _dir.File("appdata"));
        return new BackupViewModel(r, _clock, exporter, restorer, share ?? _share, _picker, _dialogs, _cacheDir, Texts, Tokyo);
    }

    private BackupViewModel CreateLoaded(RecordRepository? repo = null, IFileShareService? share = null)
    {
        var vm = Create(repo, share);
        vm.Refresh();
        return vm;
    }

    private static List<string> TrackChanges(INotifyPropertyChanged vm)
    {
        var names = new List<string>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    private static void CorruptDatabase(string path) =>
        File.WriteAllText(path, "not a database file at all, just text that is long enough to be a header");

    /// <summary>今日から 30 日以上前の記録を入れて、催促が出る状態にする。</summary>
    private void AddOldRecord() => _repo.Set(new DateOnly(2026, 10, 1), RecordStatus.Done);

    private string[] CacheFiles() =>
        Directory.Exists(_cacheDir) ? Directory.GetFiles(_cacheDir) : [];

    // ---- コンストラクタ ----

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _dir.File("appdata"));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(null!, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, null!, exporter, restorer, _share, _picker, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, null!, restorer, _share, _picker, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, exporter, null!, _share, _picker, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, null!, _picker, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, _share, null!, _dialogs, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, null!, _cacheDir, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _cacheDir, null!));
        Assert.ThrowsAny<ArgumentException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, "", Texts));
        Assert.ThrowsAny<ArgumentException>(() => new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, null!, Texts));
    }

    [Fact]
    public void Constructor_DoesNotTouchStorage()
    {
        // 起動を妨げないよう、読み込みは Refresh で行う
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = Create(uninitialized);

        Assert.Null(vm.LastBackupAt);
        Assert.False(vm.HasBackedUp);
        Assert.False(vm.ShouldRemind);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasStorageError);
        Assert.False(File.Exists(_dir.File("other.db3")));
    }

    // ---- 最終バックアップ日時 ----

    [Fact]
    public void Refresh_NoBackupYet_LastBackupIsNull()
    {
        var vm = CreateLoaded();

        Assert.Null(vm.LastBackupAt);
        Assert.False(vm.HasBackedUp);
    }

    [Fact]
    public void Refresh_ReadsLastBackupAtAsUtc()
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T15:04:05.678Z");
        var vm = CreateLoaded();

        Assert.True(vm.HasBackedUp);
        Assert.Equal(new DateTimeOffset(2026, 11, 20, 15, 4, 5, 678, TimeSpan.Zero), vm.LastBackupAt);
        Assert.Equal(TimeSpan.Zero, vm.LastBackupAt!.Value.Offset);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-11-20")]
    [InlineData("2026-11-20T15:04:05Z")]
    [InlineData("2026-13-20T15:04:05.678Z")]
    [InlineData("garbage")]
    public void Refresh_InvalidLastBackupAt_TreatedAsNotBackedUp(string value)
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, value);
        var vm = CreateLoaded();

        Assert.Null(vm.LastBackupAt);
        Assert.False(vm.HasBackedUp);
    }

    // ---- 催促 ----

    [Fact]
    public void Refresh_NoRecords_DoesNotRemind()
    {
        var vm = CreateLoaded();
        Assert.False(vm.ShouldRemind);
    }

    [Fact]
    public void Refresh_OldRecordsWithoutBackup_Reminds()
    {
        AddOldRecord();
        var vm = CreateLoaded();
        Assert.True(vm.ShouldRemind);
    }

    [Fact]
    public void Refresh_RecentBackup_DoesNotRemind()
    {
        AddOldRecord();
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T00:00:00.000Z");
        var vm = CreateLoaded();
        Assert.False(vm.ShouldRemind);
    }

    [Fact]
    public void Refresh_UsesTimeZoneForLastBackupDate()
    {
        // UTC 10/28 15:00 は JST 10/29 0:00。今日（11/27）から 29 日前なのでまだ出さない
        AddOldRecord();
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-28T15:00:00.000Z");
        Assert.False(CreateLoaded().ShouldRemind);

        // UTC 10/28 14:59 は JST 10/28。30 日前なので出す
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-28T14:59:59.999Z");
        Assert.True(CreateLoaded().ShouldRemind);
    }

    [Fact]
    public void DismissReminder_HidesReminderAndRemembersToday()
    {
        AddOldRecord();
        var vm = CreateLoaded();
        var changes = TrackChanges(vm);

        vm.DismissReminderCommand.Execute(null);

        Assert.False(vm.ShouldRemind);
        Assert.Contains(nameof(BackupViewModel.ShouldRemind), changes);
        Assert.Equal("2026-11-27", _repo.GetMeta(MetaKeys.BackupReminderDismissedOn));
        Assert.Null(_repo.GetMeta(MetaKeys.LastBackupAt)); // 「あとで」はバックアップ日時を変えない
        Assert.False(CreateLoaded().ShouldRemind);
    }

    [Fact]
    public void DismissReminder_RemindsAgainAfter30Days()
    {
        AddOldRecord();
        var vm = CreateLoaded();
        vm.DismissReminderCommand.Execute(null);

        _clock.Set(new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.FromHours(9)));
        vm.Refresh();
        Assert.False(vm.ShouldRemind);

        _clock.Set(new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.FromHours(9)));
        vm.Refresh();
        Assert.True(vm.ShouldRemind);
    }

    [Fact]
    public void DismissReminder_StorageFailure_SetsErrorAndKeepsReminder()
    {
        AddOldRecord();
        var vm = CreateLoaded();
        CorruptDatabase(_dbPath);

        vm.DismissReminderCommand.Execute(null);

        Assert.True(vm.HasStorageError);
        Assert.True(vm.ShouldRemind);
    }

    // ---- 書き出し ----

    [Fact]
    public async Task Export_SharesZipWithTitleAndContentType()
    {
        _repo.Set(new DateOnly(2026, 11, 26), RecordStatus.Done);
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        var request = Assert.Single(_share.Requests);
        Assert.Equal("share-title", request.Title);
        Assert.Equal(BackupFormat.ContentType, request.ContentType);
        Assert.True(request.FileExisted);
        Assert.Equal("undeta-backup-20261127-093015.zip", Path.GetFileName(request.FilePath));
        Assert.Equal(Path.GetFullPath(_cacheDir), Path.GetDirectoryName(Path.GetFullPath(request.FilePath)));
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task Export_SharedFileIsValidBackupOfCurrentRecords()
    {
        _repo.Set(new DateOnly(2026, 11, 25), RecordStatus.Done);
        _repo.Set(new DateOnly(2026, 11, 26), RecordStatus.Little);
        string? copied = null;
        var share = new CallbackShareService(path =>
        {
            copied = _dir.File("copied.zip");
            File.Copy(path, copied);
            return Task.CompletedTask;
        });
        var vm = CreateLoaded(share: share);

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.NotNull(copied);
        var contents = BackupReader.Load(copied!, _dir.File("work"));
        Assert.Equal(2, contents.Count);
        Assert.Equal(RecordStatus.Little, contents.Records["2026-11-26"]);
    }

    [Fact]
    public async Task Export_KeepsSharedZipForReceiverThatReadsItLater()
    {
        // Android の Share.RequestAsync は共有シートを出した時点で返り、受け取る側（ドライブ・ファイルなど）は
        // ユーザーが選んだあとに content:// からファイルを読む。返った直後に消すと保存に失敗するので、
        // 共有できたファイルは次の書き出しか次回起動時に消す（SPEC「共有後（または次回起動時）に消す」）
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        var request = Assert.Single(_share.Requests);
        Assert.True(File.Exists(request.FilePath));
        Assert.Equal([Path.GetFullPath(request.FilePath)], CacheFiles().Select(Path.GetFullPath).ToArray());
    }

    [Fact]
    public async Task Export_DeletesPreviouslySharedZipBeforeCreatingNewOne()
    {
        var vm = CreateLoaded();
        await vm.ExportCommand.ExecuteAsync(null);
        var first = _share.Requests[0].FilePath;

        _clock.Set(_clock.Now.AddMinutes(5));
        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal(2, _share.Requests.Count);
        Assert.False(File.Exists(first));
        Assert.Equal([Path.GetFullPath(_share.Requests[1].FilePath)], CacheFiles().Select(Path.GetFullPath).ToArray());
    }

    [Fact]
    public async Task Export_ShareFailure_DeletesZipImmediately()
    {
        _share.FailWith = new IOException("boom");
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.False(File.Exists(Assert.Single(_share.Requests).FilePath));
        Assert.Empty(CacheFiles());
    }

    [Fact]
    public async Task Export_UpdatesLastBackupAtAndHidesReminder()
    {
        AddOldRecord();
        var vm = CreateLoaded();
        Assert.True(vm.ShouldRemind);
        var changes = TrackChanges(vm);

        await vm.ExportCommand.ExecuteAsync(null);

        var expected = new DateTimeOffset(2026, 11, 27, 0, 30, 15, 123, TimeSpan.Zero);
        Assert.Equal(expected, vm.LastBackupAt);
        Assert.True(vm.HasBackedUp);
        Assert.False(vm.ShouldRemind);
        Assert.Equal("2026-11-27T00:30:15.123Z", _repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Contains(nameof(BackupViewModel.LastBackupAt), changes);
        Assert.Contains(nameof(BackupViewModel.HasBackedUp), changes);
        Assert.Contains(nameof(BackupViewModel.ShouldRemind), changes);
    }

    [Fact]
    public async Task Export_RaisesBackupCompleted()
    {
        var vm = CreateLoaded();
        var raised = 0;
        vm.BackupCompleted += (_, _) => raised++;

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Export_ExportFailure_ShowsErrorAndDoesNotShare()
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-01T00:00:00.000Z");
        var vm = CreateLoaded();
        var raised = 0;
        vm.BackupCompleted += (_, _) => raised++;
        CorruptDatabase(_dbPath);

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Empty(_share.Requests);
        var alert = Assert.Single(_dialogs.Alerts);
        Assert.Equal(new DialogAlert("error-title", "export-failed", "ok"), alert);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), vm.LastBackupAt);
        Assert.Equal(0, raised);
        Assert.Empty(CacheFiles());
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Export_UninitializedRepository_ShowsError()
    {
        var uninitialized = new RecordRepository(_dir.File("other.db3"), _clock);
        var vm = Create(uninitialized);

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Empty(_share.Requests);
        Assert.Equal("export-failed", Assert.Single(_dialogs.Alerts).Message);
    }

    [Fact]
    public async Task Export_ShareFailure_ShowsErrorAndRestoresPreviousLastBackupAt()
    {
        AddOldRecord();
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");
        _share.FailWith = new InvalidOperationException("share sheet unavailable");
        var vm = CreateLoaded();
        Assert.True(vm.ShouldRemind);
        var raised = 0;
        vm.BackupCompleted += (_, _) => raised++;

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Single(_share.Requests);
        Assert.Equal(new DialogAlert("error-title", "share-failed", "ok"), Assert.Single(_dialogs.Alerts));
        // ファイルを渡せなかったので、バックアップしたことにしない
        Assert.Equal("2026-10-01T00:00:00.000Z", _repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), vm.LastBackupAt);
        Assert.True(vm.ShouldRemind);
        Assert.Equal(0, raised);
        Assert.Empty(CacheFiles());
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Export_ShareFailure_WithoutPreviousBackup_RemovesLastBackupAt()
    {
        _share.FailWith = new IOException("boom");
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Null(_repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Null(vm.LastBackupAt);
        Assert.False(vm.HasBackedUp);
        Assert.Equal("share-failed", Assert.Single(_dialogs.Alerts).Message);
    }

    [Fact]
    public async Task Export_ShareCanceledByException_TreatedAsFailure()
    {
        _share.FailWith = new OperationCanceledException();
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Null(_repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal("share-failed", Assert.Single(_dialogs.Alerts).Message);
    }

    [Fact]
    public async Task Export_AlertsDoNotContainRecordDates()
    {
        _repo.Set(new DateOnly(2026, 11, 26), RecordStatus.Done);
        _share.FailWith = new IOException("2026-11-26");
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        var alert = Assert.Single(_dialogs.Alerts);
        Assert.DoesNotContain("2026", alert.Title + alert.Message + alert.Ok);
    }

    [Fact]
    public async Task Export_LeavesOtherCacheFilesAlone()
    {
        Directory.CreateDirectory(_cacheDir);
        var other = Path.Combine(_cacheDir, "something-else.txt");
        File.WriteAllText(other, "keep");
        var vm = CreateLoaded();

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(File.Exists(other));
        Assert.Equal(2, CacheFiles().Length);
    }

    [Fact]
    public async Task Export_BeforeCreating_LeavesOtherCacheFilesAlone()
    {
        Directory.CreateDirectory(_cacheDir);
        var other = Path.Combine(_cacheDir, "something-else.txt");
        File.WriteAllText(other, "keep");
        var vm = CreateLoaded();
        await vm.ExportCommand.ExecuteAsync(null);

        _clock.Set(_clock.Now.AddMinutes(5));
        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(File.Exists(other));
        Assert.Equal(2, CacheFiles().Length);
    }

    [Fact]
    public async Task Export_WhileBusy_CannotRunTwice()
    {
        var gate = new TaskCompletionSource();
        var calls = 0;
        var share = new CallbackShareService(_ =>
        {
            calls++;
            return gate.Task;
        });
        var vm = CreateLoaded(share: share);
        var changes = TrackChanges(vm);

        var first = vm.ExportCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        Assert.Contains(nameof(BackupViewModel.IsBusy), changes);
        Assert.False(vm.ExportCommand.CanExecute(null));
        Assert.False(vm.DismissReminderCommand.CanExecute(null));

        gate.SetResult();
        await first;

        Assert.Equal(1, calls);
        Assert.False(vm.IsBusy);
        Assert.True(vm.ExportCommand.CanExecute(null));
        Assert.True(vm.DismissReminderCommand.CanExecute(null));
    }

    [Fact]
    public async Task Export_RecoversFromStorageErrorFlag()
    {
        var vm = CreateLoaded();
        var good = File.ReadAllBytes(_dbPath);
        CorruptDatabase(_dbPath);
        vm.Refresh();
        Assert.True(vm.HasStorageError);

        File.WriteAllBytes(_dbPath, good);
        await vm.ExportCommand.ExecuteAsync(null);

        Assert.False(vm.HasStorageError);
        Assert.True(vm.HasBackedUp);
    }

    // ---- 読み込みの失敗 ----

    [Fact]
    public void Refresh_StorageFailure_SetsErrorAndKeepsValues()
    {
        AddOldRecord();
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");
        var vm = CreateLoaded();

        CorruptDatabase(_dbPath);
        vm.Refresh();

        Assert.True(vm.HasStorageError);
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), vm.LastBackupAt);
        Assert.True(vm.ShouldRemind);
    }

    [Fact]
    public void Refresh_UninitializedRepository_SetsError()
    {
        var vm = Create(new RecordRepository(_dir.File("other.db3"), _clock));
        vm.Refresh();
        Assert.True(vm.HasStorageError);
    }

    [Fact]
    public async Task ExportedZip_ContainsExactlyTwoEntries()
    {
        // 共有シートに渡す ZIP が書き出しと同じ形式であること（念のため ViewModel 経由でも確認）
        string? copied = null;
        var share = new CallbackShareService(path =>
        {
            copied = _dir.File("copy2.zip");
            File.Copy(path, copied);
            return Task.CompletedTask;
        });
        var vm = CreateLoaded(share: share);
        await vm.ExportCommand.ExecuteAsync(null);

        using var zip = ZipFile.OpenRead(copied!);
        Assert.Equal(
            new[] { BackupFormat.ManifestEntryName, BackupFormat.DatabaseEntryName },
            zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    /// <summary>共有のたびに任意の処理を行う共有シート（共有中の状態を確かめる・ファイルを写す）。</summary>
    private sealed class CallbackShareService(Func<string, Task> onShare) : IFileShareService
    {
        public Task ShareFileAsync(string title, string filePath, string contentType) => onShare(filePath);
    }
}
