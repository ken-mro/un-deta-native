using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// バックアップ ZIP の書き出し（SPEC「バックアップ」）。
/// 中身はちょうど manifest.json と undeta.db3 の2つ。DB は VACUUM INTO で作ったスナップショット。
/// </summary>
public sealed class BackupExporterTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));

    public void Dispose() => _dir.Dispose();

    private string DbPath => _dir.File("data/undeta.db3");

    private string CacheDir
    {
        get
        {
            var path = _dir.File("cache");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private RecordRepository CreateRepo()
    {
        var repo = new RecordRepository(DbPath, _clock);
        repo.Initialize();
        return repo;
    }

    private BackupExporter CreateExporter(RecordRepository repo, string appVersion = "1.0") =>
        new(repo, _clock, appVersion);

    private static DateOnly D(string key) => DateKey.Parse(key);

    private static List<ZipArchiveEntry> Entries(ZipArchive zip) => zip.Entries.ToList();

    private static byte[] ReadEntry(string zipPath, string name)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var entry = zip.GetEntry(name) ?? throw new Xunit.Sdk.XunitException("entry not found: " + name);
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static JsonElement ReadManifest(string zipPath) =>
        JsonDocument.Parse(ReadEntry(zipPath, "manifest.json")).RootElement.Clone();

    private string ExtractDb(string zipPath)
    {
        var path = _dir.File("extracted-" + Guid.NewGuid().ToString("N") + ".db3");
        File.WriteAllBytes(path, ReadEntry(zipPath, "undeta.db3"));
        return path;
    }

    private static SqliteConnection OpenReadOnly(string path)
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        conn.Open();
        return conn;
    }

    private static object? Scalar(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    // ---- 定数・ファイル名 ----

    [Fact]
    public void Format_constants_match_spec()
    {
        Assert.Equal("un-deta-backup", BackupFormat.Format);
        Assert.Equal(1, BackupFormat.FormatVersion);
        Assert.Equal("manifest.json", BackupFormat.ManifestEntryName);
        Assert.Equal("undeta.db3", BackupFormat.DatabaseEntryName);
    }

    [Fact]
    public void File_name_uses_local_time()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 30, 15, 999, TimeSpan.FromHours(9));
        Assert.Equal("undeta-backup-20261127-093015.zip", BackupFormat.FileNameFor(now));
    }

    [Fact]
    public void File_name_pads_single_digits()
    {
        var now = new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.FromHours(-5));
        Assert.Equal("undeta-backup-20270102-030405.zip", BackupFormat.FileNameFor(now));
    }

    [Fact]
    public void File_name_does_not_convert_to_utc()
    {
        // ローカルでは 1/1 0:00:00 だが、UTC では前年の 12/31
        var now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(9));
        Assert.Equal("undeta-backup-20270101-000000.zip", BackupFormat.FileNameFor(now));
    }

    [Fact]
    public void File_name_uses_invariant_digits_regardless_of_culture()
    {
        var original = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("ar-SA");
            var now = new DateTimeOffset(2026, 11, 27, 9, 30, 15, TimeSpan.Zero);
            Assert.Equal("undeta-backup-20261127-093015.zip", BackupFormat.FileNameFor(now));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    // ---- manifest.json ----

    [Fact]
    public void Manifest_json_has_spec_shape_and_order()
    {
        var manifest = new BackupManifest(
            BackupFormat.Format, BackupFormat.FormatVersion, 1, "2026-11-27T00:30:15.123Z", "1.0", 42,
            new BackupFileEntry("00ff", 8192));
        Assert.Equal(
            """{"format":"un-deta-backup","formatVersion":1,"schemaVersion":1,"createdAt":"2026-11-27T00:30:15.123Z","appVersion":"1.0","recordCount":42,"files":{"undeta.db3":{"sha256":"00ff","size":8192}}}""",
            manifest.ToJson());
    }

    [Fact]
    public void Manifest_json_escapes_app_version()
    {
        var manifest = new BackupManifest(
            BackupFormat.Format, BackupFormat.FormatVersion, 1, "2026-11-27T00:30:15.123Z", "1.0 \"beta\"", 0,
            new BackupFileEntry("00", 1));
        var root = JsonDocument.Parse(manifest.ToJson()).RootElement;
        Assert.Equal("1.0 \"beta\"", root.GetProperty("appVersion").GetString());
    }

    // ---- 書き出し ----

    [Fact]
    public void Export_writes_zip_with_spec_file_name_into_output_directory()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);

        Assert.Equal("undeta-backup-20261127-093015.zip", result.FileName);
        Assert.Equal(Path.Combine(CacheDir, result.FileName), result.FilePath);
        Assert.True(File.Exists(result.FilePath));
    }

    [Fact]
    public void Zip_contains_exactly_manifest_and_db_in_order()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);

        using var zip = ZipFile.OpenRead(result.FilePath);
        Assert.Equal(["manifest.json", "undeta.db3"], Entries(zip).Select(e => e.FullName).ToArray());
    }

    [Fact]
    public void Manifest_fields_match_contents()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        repo.Set(D("2026-11-02"), RecordStatus.Little);
        repo.Set(D("2024-02-29"), RecordStatus.Done);

        var result = CreateExporter(repo, "1.2.3").Export(CacheDir);
        var m = ReadManifest(result.FilePath);

        Assert.Equal("un-deta-backup", m.GetProperty("format").GetString());
        Assert.Equal(1, m.GetProperty("formatVersion").GetInt32());
        Assert.Equal(1, m.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("2026-11-27T00:30:15.123Z", m.GetProperty("createdAt").GetString());
        Assert.Equal("1.2.3", m.GetProperty("appVersion").GetString());
        Assert.Equal(3, m.GetProperty("recordCount").GetInt32());

        var files = m.GetProperty("files");
        Assert.Equal(["undeta.db3"], files.EnumerateObject().Select(p => p.Name).ToArray());

        var db = ReadEntry(result.FilePath, "undeta.db3");
        var file = files.GetProperty("undeta.db3");
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(db)), file.GetProperty("sha256").GetString());
        Assert.Equal(db.LongLength, file.GetProperty("size").GetInt64());
    }

    [Fact]
    public void Result_manifest_equals_written_manifest()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        var result = CreateExporter(repo).Export(CacheDir);

        Assert.Equal(result.Manifest.ToJson(), System.Text.Encoding.UTF8.GetString(ReadEntry(result.FilePath, "manifest.json")));
        Assert.Equal(1, result.Manifest.RecordCount);
        Assert.Matches("^[0-9a-f]{64}$", result.Manifest.Database.Sha256);
    }

    [Fact]
    public void Manifest_is_utf8_without_bom()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);
        var bytes = ReadEntry(result.FilePath, "manifest.json");
        Assert.Equal((byte)'{', bytes[0]);
    }

    [Fact]
    public void Db_snapshot_is_valid_database_with_same_records_and_schema()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        repo.Set(D("2026-11-02"), RecordStatus.Little);
        repo.SetMeta("some_key", "some value");

        var result = CreateExporter(repo).Export(CacheDir);
        var extracted = ExtractDb(result.FilePath);

        using (var conn = OpenReadOnly(extracted))
        {
            Assert.Equal("ok", Scalar(conn, "PRAGMA integrity_check"));
            Assert.Equal(1L, Scalar(conn, "PRAGMA user_version"));
            Assert.Equal(2L, Scalar(conn, "SELECT count(*) FROM records"));
            Assert.Equal(1L, Scalar(conn, "SELECT status FROM records WHERE date = '2026-11-01'"));
            Assert.Equal(3L, Scalar(conn, "SELECT status FROM records WHERE date = '2026-11-02'"));
            Assert.Equal("some value", Scalar(conn, "SELECT value FROM meta WHERE key = 'some_key'"));
        }

        // スナップショットは通常のリポジトリとしても開ける
        var restored = new RecordRepository(extracted, _clock);
        restored.Initialize();
        Assert.Equal(repo.GetAll(), restored.GetAll());
    }

    [Fact]
    public void Empty_database_exports_zero_records()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);

        Assert.Equal(0, ReadManifest(result.FilePath).GetProperty("recordCount").GetInt32());
        using var conn = OpenReadOnly(ExtractDb(result.FilePath));
        Assert.Equal("ok", Scalar(conn, "PRAGMA integrity_check"));
        Assert.Equal(0L, Scalar(conn, "SELECT count(*) FROM records"));
    }

    [Fact]
    public void Export_updates_last_backup_at_to_created_at()
    {
        var repo = CreateRepo();
        Assert.Null(repo.GetMeta(MetaKeys.LastBackupAt));

        CreateExporter(repo).Export(CacheDir);

        Assert.Equal("2026-11-27T00:30:15.123Z", repo.GetMeta(MetaKeys.LastBackupAt));
    }

    [Fact]
    public void Snapshot_is_taken_before_last_backup_at_is_updated()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);

        using var conn = OpenReadOnly(ExtractDb(result.FilePath));
        Assert.Equal(0L, Scalar(conn, "SELECT count(*) FROM meta WHERE key = 'last_backup_at'"));
    }

    [Fact]
    public void Export_leaves_no_temporary_files_besides_the_zip()
    {
        var repo = CreateRepo();
        var result = CreateExporter(repo).Export(CacheDir);

        Assert.Equal([result.FileName], Directory.GetFiles(CacheDir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Live_database_is_unchanged_usable_and_not_locked_after_export()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        var before = repo.GetAll();

        CreateExporter(repo).Export(CacheDir);

        Assert.Equal(before, repo.GetAll());
        repo.Set(D("2026-11-03"), RecordStatus.Little);
        Assert.Equal(2, repo.Count());

        // 書き出し後に DB ファイルを掴んでいない（移動できる）
        var moved = _dir.File("moved.db3");
        File.Move(DbPath, moved);
        File.Move(moved, DbPath);
    }

    [Fact]
    public void Export_creates_output_directory_if_missing()
    {
        var repo = CreateRepo();
        var output = Path.Combine(CacheDir, "nested", "dir");
        var result = CreateExporter(repo).Export(output);
        Assert.True(File.Exists(result.FilePath));
    }

    [Fact]
    public void Two_exports_in_the_same_second_overwrite_with_latest()
    {
        var repo = CreateRepo();
        var exporter = CreateExporter(repo);
        exporter.Export(CacheDir);
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        var second = exporter.Export(CacheDir);

        Assert.Equal(1, ReadManifest(second.FilePath).GetProperty("recordCount").GetInt32());
        Assert.Single(Directory.GetFiles(CacheDir));
    }

    // ---- WriteTo（復元前の退避などで使う。last_backup_at は変えない） ----

    [Fact]
    public void WriteTo_writes_same_format_without_updating_last_backup_at()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        var target = Path.Combine(_dir.File("backups"), "before-restore.zip");

        var result = CreateExporter(repo).WriteTo(target);

        Assert.Equal(target, result.FilePath);
        Assert.Equal("before-restore.zip", result.FileName);
        Assert.Equal(1, ReadManifest(target).GetProperty("recordCount").GetInt32());
        using (var zip = ZipFile.OpenRead(target))
        {
            Assert.Equal(["manifest.json", "undeta.db3"], Entries(zip).Select(e => e.FullName).ToArray());
        }
        Assert.Null(repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(["before-restore.zip"], Directory.GetFiles(_dir.File("backups")).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void WriteTo_replaces_existing_file()
    {
        var repo = CreateRepo();
        var target = _dir.File("before-restore.zip");
        File.WriteAllText(target, "old");

        CreateExporter(repo).WriteTo(target);

        using var zip = ZipFile.OpenRead(target);
        Assert.Equal(2, zip.Entries.Count);
    }

    [Fact]
    public void Failed_write_keeps_existing_file_and_leaves_no_temporary_files()
    {
        var notInitialized = new RecordRepository(DbPath, _clock);
        var target = Path.Combine(CacheDir, "before-restore.zip");
        File.WriteAllText(target, "old");

        Assert.Throws<InvalidOperationException>(() => CreateExporter(notInitialized).WriteTo(target));

        Assert.Equal("old", File.ReadAllText(target));
        Assert.Equal(["before-restore.zip"], Directory.GetFiles(CacheDir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Failed_export_does_not_update_last_backup_at()
    {
        var repo = CreateRepo();
        // 出力先にファイルがあってディレクトリを作れない
        var blocked = _dir.File("blocked");
        File.WriteAllText(blocked, "x");

        Assert.ThrowsAny<IOException>(() => CreateExporter(repo).Export(blocked));
        Assert.Null(repo.GetMeta(MetaKeys.LastBackupAt));
    }

    // ---- 引数 ----

    [Fact]
    public void Constructor_rejects_invalid_arguments()
    {
        var repo = new RecordRepository(DbPath, _clock);
        Assert.Throws<ArgumentNullException>(() => new BackupExporter(null!, _clock, "1.0"));
        Assert.Throws<ArgumentNullException>(() => new BackupExporter(repo, null!, "1.0"));
        Assert.ThrowsAny<ArgumentException>(() => new BackupExporter(repo, _clock, ""));
        Assert.ThrowsAny<ArgumentException>(() => new BackupExporter(repo, _clock, null!));
    }

    [Fact]
    public void Export_and_WriteTo_reject_empty_paths()
    {
        var exporter = CreateExporter(CreateRepo());
        Assert.ThrowsAny<ArgumentException>(() => exporter.Export(""));
        Assert.ThrowsAny<ArgumentException>(() => exporter.WriteTo(""));
    }

    // ---- 一時ファイルの後始末（次回起動時） ----

    [Fact]
    public void DeleteTemporaryFiles_removes_exported_zips_and_leftover_work_files_only()
    {
        var cache = CacheDir;
        File.WriteAllText(Path.Combine(cache, "undeta-backup-20261127-093015.zip"), "x");
        File.WriteAllText(Path.Combine(cache, "undeta-backup-20261126-010203.zip"), "x");
        File.WriteAllText(Path.Combine(cache, BackupExporter.WorkFilePrefix + "abc.tmp"), "x");
        File.WriteAllText(Path.Combine(cache, "other.zip"), "keep");
        File.WriteAllText(Path.Combine(cache, "undeta-backup-notes.txt"), "keep");
        Directory.CreateDirectory(Path.Combine(cache, "undeta-backup-dir.zip"));

        var deleted = BackupExporter.DeleteTemporaryFiles(cache);

        Assert.Equal(3, deleted);
        Assert.Equal(
            ["other.zip", "undeta-backup-notes.txt"],
            Directory.GetFiles(cache).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
        Assert.True(Directory.Exists(Path.Combine(cache, "undeta-backup-dir.zip")));
    }

    [Fact]
    public void DeleteTemporaryFiles_on_missing_directory_returns_zero()
    {
        Assert.Equal(0, BackupExporter.DeleteTemporaryFiles(_dir.File("missing")));
    }
}
