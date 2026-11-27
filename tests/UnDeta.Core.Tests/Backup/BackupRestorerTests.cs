using Microsoft.Data.Sqlite;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// 復元の適用（SPEC「バックアップ」）: 適用前に今の DB を
/// <c>AppDataDirectory/backups/before-restore.zip</c>（最新1つだけ、書き出しと同じ形式）に退避してから、
/// 1つのトランザクションで上書き／統合する。退避に失敗したら適用しない。適用に失敗しても元のデータと退避が残る。
/// </summary>
public sealed class BackupRestorerTests : IDisposable
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, TimeSpan.FromHours(9)));

    public void Dispose() => _dir.Dispose();

    private string AppData => _dir.File("appdata");

    private string DbPath => Path.Combine(AppData, "undeta.db3");

    private string BackupsDir => Path.Combine(AppData, "backups");

    private string SafetyPath => Path.Combine(BackupsDir, "before-restore.zip");

    private string WorkDir
    {
        get
        {
            var path = _dir.File("work");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private static DateOnly D(string key) => DateKey.Parse(key);

    private static Dictionary<string, RecordStatus> R(params (string Date, RecordStatus Status)[] items) =>
        items.ToDictionary(i => i.Date, i => i.Status, StringComparer.Ordinal);

    private RecordRepository CreateWith(params (string Date, RecordStatus Status)[] items)
    {
        var repo = new RecordRepository(DbPath, _clock);
        repo.Initialize();
        foreach (var (date, status) in items)
        {
            repo.Set(D(date), status);
        }
        return repo;
    }

    private BackupRestorer CreateRestorer(RecordRepository repo) =>
        new(repo, new BackupExporter(repo, _clock, "1.0"), AppData);

    private BackupContents LoadSafety() => BackupReader.Load(SafetyPath, WorkDir);

    private void Exec(string sql)
    {
        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    // ---- 退避先 ----

    [Fact]
    public void Safety_backup_path_is_backups_before_restore_zip_under_app_data()
    {
        Assert.Equal("backups", BackupRestorer.SafetyBackupDirectoryName);
        Assert.Equal("before-restore.zip", BackupRestorer.SafetyBackupFileName);
        Assert.Equal(SafetyPath, BackupRestorer.SafetyBackupPathFor(AppData));

        var repo = CreateWith();
        Assert.Equal(Path.GetFullPath(SafetyPath), CreateRestorer(repo).SafetyBackupPath);
    }

    [Fact]
    public void No_safety_backup_before_first_restore()
    {
        var repo = CreateWith(("2026-11-01", Done));
        var restorer = CreateRestorer(repo);

        Assert.False(restorer.HasSafetyBackup);
        Assert.False(File.Exists(SafetyPath));
    }

    // ---- 上書き ----

    [Fact]
    public void Overwrite_saves_current_data_then_applies()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        var restorer = CreateRestorer(repo);

        var result = restorer.Overwrite(R(("2026-11-10", Done)));

        Assert.Equal(R(("2026-11-10", Done)), repo.GetAll());
        Assert.True(restorer.HasSafetyBackup);
        Assert.Equal(Path.GetFullPath(SafetyPath), result.FilePath);
        Assert.Equal("before-restore.zip", result.FileName);
        Assert.Equal(2, result.Manifest.RecordCount);

        var saved = LoadSafety();
        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), saved.Records);
    }

    [Fact]
    public void Safety_backup_has_the_same_format_as_export()
    {
        var repo = CreateWith(("2026-11-01", Done));
        CreateRestorer(repo).Overwrite(R());

        var saved = LoadSafety();
        Assert.Equal(BackupFormat.Format, saved.Manifest.Format);
        Assert.Equal(BackupFormat.FormatVersion, saved.Manifest.FormatVersion);
        Assert.Equal(RecordRepository.CurrentSchemaVersion, saved.Manifest.SchemaVersion);
        Assert.Equal("1.0", saved.Manifest.AppVersion);
        Assert.Equal(D("2026-11-01"), saved.FirstDate);
    }

    [Fact]
    public void Overwrite_with_empty_input_clears_records_but_keeps_them_in_safety_backup()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));

        CreateRestorer(repo).Overwrite(R());

        Assert.Empty(repo.GetAll());
        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), LoadSafety().Records);
    }

    [Fact]
    public void Safety_backup_of_empty_database_has_zero_records()
    {
        var repo = CreateWith();

        CreateRestorer(repo).Overwrite(R(("2026-11-01", Done)));

        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
        Assert.Equal(0, LoadSafety().Count);
    }

    // ---- 統合 ----

    [Theory]
    [InlineData(ConflictResolution.PreferIncoming, RecordStatus.Done)]
    [InlineData(ConflictResolution.PreferCurrent, RecordStatus.Little)]
    public void Merge_saves_current_data_then_applies(ConflictResolution resolution, RecordStatus expectedConflictDay)
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        var restorer = CreateRestorer(repo);

        restorer.Merge(R(("2026-11-02", Done), ("2026-11-03", Little)), resolution);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", expectedConflictDay), ("2026-11-03", Little)), repo.GetAll());
        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), LoadSafety().Records);
    }

    // ---- 最新1つだけ ----

    [Fact]
    public void Second_restore_replaces_safety_backup_with_latest_state()
    {
        var repo = CreateWith(("2026-11-01", Done));
        var restorer = CreateRestorer(repo);

        restorer.Overwrite(R(("2026-11-05", Little)));
        restorer.Merge(R(("2026-11-06", Done)), ConflictResolution.PreferIncoming);

        Assert.Equal(R(("2026-11-05", Little)), LoadSafety().Records);
        Assert.Equal(["before-restore.zip"], Directory.GetFiles(BackupsDir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Restore_leaves_no_work_files_and_does_not_touch_other_files()
    {
        var repo = CreateWith(("2026-11-01", Done));
        Directory.CreateDirectory(BackupsDir);
        File.WriteAllText(Path.Combine(BackupsDir, "note.txt"), "keep");

        CreateRestorer(repo).Overwrite(R(("2026-11-02", Done)));

        Assert.Equal(
            ["before-restore.zip", "note.txt"],
            Directory.GetFiles(BackupsDir).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("keep", File.ReadAllText(Path.Combine(BackupsDir, "note.txt")));
    }

    [Fact]
    public void Restore_does_not_update_last_backup_at()
    {
        var repo = CreateWith(("2026-11-01", Done));
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");

        CreateRestorer(repo).Overwrite(R());

        Assert.Equal("2026-10-01T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
    }

    // ---- 退避に失敗したら適用しない ----

    [Fact]
    public void When_backups_directory_cannot_be_created_nothing_is_applied()
    {
        var repo = CreateWith(("2026-11-01", Done));
        File.WriteAllText(BackupsDir, "not a directory");
        var restorer = CreateRestorer(repo);

        var ex = Assert.Throws<SafetyBackupException>(() => restorer.Overwrite(R(("2026-11-10", Done))));

        Assert.NotNull(ex.InnerException);
        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
        Assert.Equal("not a directory", File.ReadAllText(BackupsDir));
    }

    [Fact]
    public void When_safety_file_cannot_be_replaced_nothing_is_applied_and_no_work_files_remain()
    {
        var repo = CreateWith(("2026-11-01", Done));
        // before-restore.zip の位置にディレクトリがあって置き換えられない
        Directory.CreateDirectory(SafetyPath);
        var restorer = CreateRestorer(repo);

        Assert.Throws<SafetyBackupException>(() =>
            restorer.Merge(R(("2026-11-10", Done)), ConflictResolution.PreferIncoming));

        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
        Assert.Equal([SafetyPath], Directory.GetFileSystemEntries(BackupsDir));
        Assert.False(restorer.HasSafetyBackup);
    }

    [Fact]
    public void When_database_cannot_be_snapshotted_nothing_is_applied_and_previous_safety_backup_remains()
    {
        var repo = CreateWith(("2026-11-01", Done));
        var restorer = CreateRestorer(repo);
        restorer.Overwrite(R(("2026-11-02", Done)));
        var before = File.ReadAllBytes(SafetyPath);

        // DB ファイルを壊す（スナップショットが作れない）
        File.WriteAllText(DbPath, "this is not a sqlite database, just text that is long enough to be read");

        Assert.Throws<SafetyBackupException>(() => restorer.Overwrite(R(("2026-11-03", Done))));
        Assert.Equal(before, File.ReadAllBytes(SafetyPath));
    }

    [Fact]
    public void Safety_backup_exception_message_does_not_contain_paths_or_records()
    {
        var repo = CreateWith(("2026-11-01", Done));
        File.WriteAllText(BackupsDir, "x");

        var ex = Assert.Throws<SafetyBackupException>(() =>
            CreateRestorer(repo).Overwrite(R(("2026-11-10", Done))));

        Assert.DoesNotContain(AppData, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-11", ex.Message, StringComparison.Ordinal);
    }

    // ---- 適用に失敗しても元のデータと退避が残る ----

    [Fact]
    public void When_apply_fails_original_data_and_safety_backup_remain()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        Exec("CREATE TRIGGER fail_insert BEFORE INSERT ON records WHEN NEW.date = '2026-11-20' BEGIN SELECT RAISE(ABORT, 'boom'); END;");
        var restorer = CreateRestorer(repo);

        Assert.Throws<SqliteException>(() =>
            restorer.Overwrite(R(("2026-11-02", Done), ("2026-11-10", Done), ("2026-11-20", Little))));

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), repo.GetAll());
        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), LoadSafety().Records);
    }

    [Fact]
    public void Safety_backup_can_be_restored_with_overwrite()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        var restorer = CreateRestorer(repo);
        restorer.Overwrite(R(("2026-11-10", Done)));

        // 退避から戻す（戻す操作でも退避は今の状態に入れ替わる）
        var saved = LoadSafety();
        restorer.Overwrite(saved.Records);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), repo.GetAll());
        Assert.Equal(R(("2026-11-10", Done)), LoadSafety().Records);
    }

    // ---- 入力の検証は退避の前 ----

    [Fact]
    public void Invalid_input_is_rejected_before_safety_backup_is_replaced()
    {
        var repo = CreateWith(("2026-11-01", Done));
        var restorer = CreateRestorer(repo);
        restorer.Overwrite(R(("2026-11-02", Done)));
        var before = File.ReadAllBytes(SafetyPath);

        Assert.ThrowsAny<ArgumentException>(() => restorer.Overwrite(R(("2026-13-01", Done))));
        Assert.ThrowsAny<ArgumentException>(() => restorer.Overwrite(R(("2026-11-03", RecordStatus.None))));
        Assert.ThrowsAny<ArgumentException>(() =>
            restorer.Merge(R(("2026-11-03", (RecordStatus)2)), ConflictResolution.PreferIncoming));
        Assert.ThrowsAny<ArgumentException>(() =>
            restorer.Merge(R(("2026-11-03", Done)), (ConflictResolution)99));
        Assert.Throws<ArgumentNullException>(() => restorer.Overwrite(null!));
        Assert.Throws<ArgumentNullException>(() => restorer.Merge(null!, ConflictResolution.PreferIncoming));

        Assert.Equal(before, File.ReadAllBytes(SafetyPath));
        Assert.Equal(R(("2026-11-02", Done)), repo.GetAll());
    }

    [Fact]
    public void Constructor_rejects_invalid_arguments()
    {
        var repo = new RecordRepository(DbPath, _clock);
        var exporter = new BackupExporter(repo, _clock, "1.0");
        Assert.Throws<ArgumentNullException>(() => new BackupRestorer(null!, exporter, AppData));
        Assert.Throws<ArgumentNullException>(() => new BackupRestorer(repo, null!, AppData));
        Assert.ThrowsAny<ArgumentException>(() => new BackupRestorer(repo, exporter, ""));
        Assert.ThrowsAny<ArgumentException>(() => BackupRestorer.SafetyBackupPathFor(""));
    }
}
