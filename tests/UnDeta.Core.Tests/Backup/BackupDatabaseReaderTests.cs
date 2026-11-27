using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// 取り出した DB の検証と読み込み（SPEC「バックアップ」の復元: integrity_check、user_version、records の列、全行の日付・状態）。
/// DB も信頼できない入力として扱う。どの失敗でも既存データは変わらず、一時ファイルも残らない。
/// </summary>
public sealed class BackupDatabaseReaderTests : IDisposable
{
    private const string RecordsTableSql = """
        CREATE TABLE records (
            date TEXT PRIMARY KEY,
            status INTEGER NOT NULL CHECK (status IN (1, 3)),
            updated_at TEXT NOT NULL
        );
        CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """;

    /// <summary>旧値 2 や不正な値を入れられるように CHECK 制約を外した records。</summary>
    private const string LooseRecordsTableSql = """
        CREATE TABLE records (
            date TEXT PRIMARY KEY,
            status INTEGER NOT NULL,
            updated_at TEXT NOT NULL
        );
        CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));

    public void Dispose() => _dir.Dispose();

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

    private RecordRepository CreateRepo(string name = "data/undeta.db3")
    {
        var repo = new RecordRepository(_dir.File(name), _clock);
        repo.Initialize();
        return repo;
    }

    /// <summary>書き出し機能で作った正しいバックアップ ZIP のパス。</summary>
    private string ExportValid(Action<RecordRepository>? fill = null)
    {
        var repo = CreateRepo("source-" + Guid.NewGuid().ToString("N") + "/undeta.db3");
        fill?.Invoke(repo);
        var outDir = _dir.File("exported-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outDir);
        return new BackupExporter(repo, _clock, "1.0").Export(outDir).FilePath;
    }

    /// <summary>任意の SQL で DB を作り、そのバイト列を返す。</summary>
    private byte[] BuildDb(string sql, int userVersion = 1, Action<SqliteConnection>? fill = null)
    {
        var path = _dir.File("built-" + Guid.NewGuid().ToString("N") + ".db3");
        using (var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString()))
        {
            conn.Open();
            Exec(conn, sql);
            Exec(conn, "PRAGMA user_version = " + userVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
            fill?.Invoke(conn);
        }
        return File.ReadAllBytes(path);
    }

    private static void Exec(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void Insert(SqliteConnection conn, object date, object status, string updatedAt = "2026-11-27T00:00:00.000Z")
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO records (date, status, updated_at) VALUES ($d, $s, $u)";
        cmd.Parameters.AddWithValue("$d", date);
        cmd.Parameters.AddWithValue("$s", status);
        cmd.Parameters.AddWithValue("$u", updatedAt);
        cmd.ExecuteNonQuery();
    }

    private static int CountRows(byte[] db, string dir)
    {
        var path = Path.Combine(dir, "count-" + Guid.NewGuid().ToString("N") + ".db3");
        File.WriteAllBytes(path, db);
        try
        {
            using var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM records";
            return Convert.ToInt32(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (SqliteException)
        {
            return 0;
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>DB のバイト列と、それに合った（または指定した）manifest で ZIP を作る。</summary>
    private string ZipDb(byte[] db, int schemaVersion = 1, int? recordCount = null)
    {
        var count = recordCount ?? CountRows(db, _dir.Path);
        var manifest = "{\"format\":\"un-deta-backup\",\"formatVersion\":1,\"schemaVersion\":"
            + schemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ",\"createdAt\":\"2026-11-27T00:30:15.123Z\",\"appVersion\":\"1.0\",\"recordCount\":"
            + count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ",\"files\":{\"undeta.db3\":{\"sha256\":\"" + Convert.ToHexStringLower(SHA256.HashData(db))
            + "\",\"size\":" + db.LongLength.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}}}";

        var path = _dir.File("crafted-" + Guid.NewGuid().ToString("N") + ".zip");
        using (var fs = new FileStream(path, FileMode.CreateNew))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (name, data) in new[] { ("manifest.json", Encoding.UTF8.GetBytes(manifest)), ("undeta.db3", db) })
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(data);
            }
        }
        return path;
    }

    private BackupError LoadError(string zipPath)
    {
        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Load(zipPath, WorkDir));
        return ex.Error;
    }

    private void AssertNoFilesLeft() => Assert.Empty(Directory.EnumerateFileSystemEntries(WorkDir));

    // ---- 正常系 ----

    [Fact]
    public void Loads_records_from_exported_backup()
    {
        var path = ExportValid(r =>
        {
            r.Set(D("2026-11-01"), RecordStatus.Done);
            r.Set(D("2024-02-29"), RecordStatus.Little);
            r.Set(D("2025-12-31"), RecordStatus.Done);
        });

        var contents = BackupReader.Load(path, WorkDir);

        Assert.Equal(
            [
                new KeyValuePair<string, RecordStatus>("2024-02-29", RecordStatus.Little),
                new KeyValuePair<string, RecordStatus>("2025-12-31", RecordStatus.Done),
                new KeyValuePair<string, RecordStatus>("2026-11-01", RecordStatus.Done),
            ],
            contents.Records.ToArray());
        Assert.Equal(3, contents.Count);
        Assert.Equal(D("2024-02-29"), contents.FirstDate);
        Assert.Equal(D("2026-11-01"), contents.LastDate);
        Assert.Equal(3, contents.Manifest.RecordCount);
    }

    [Fact]
    public void Loads_empty_backup_with_no_dates()
    {
        var contents = BackupReader.Load(ExportValid(), WorkDir);

        Assert.Empty(contents.Records);
        Assert.Equal(0, contents.Count);
        Assert.Null(contents.FirstDate);
        Assert.Null(contents.LastDate);
    }

    [Fact]
    public void Single_record_is_both_first_and_last()
    {
        var contents = BackupReader.Load(ExportValid(r => r.Set(D("2026-01-01"), RecordStatus.Little)), WorkDir);

        Assert.Equal(D("2026-01-01"), contents.FirstDate);
        Assert.Equal(D("2026-01-01"), contents.LastDate);
    }

    [Fact]
    public void Loads_from_non_seekable_stream()
    {
        var bytes = File.ReadAllBytes(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)));
        using var stream = new NonSeekableStream(new MemoryStream(bytes));

        var contents = BackupReader.Load(stream, WorkDir);

        Assert.Equal(1, contents.Count);
        AssertNoFilesLeft();
    }

    [Fact]
    public void Loaded_records_can_be_applied_to_repository()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-10-10"), RecordStatus.Little);
        var contents = BackupReader.Load(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)), WorkDir);

        repo.ApplyOverwrite(contents.Records);

        Assert.Equal([new KeyValuePair<string, RecordStatus>("2026-11-01", RecordStatus.Done)], repo.GetAll().ToArray());
    }

    [Fact]
    public void Records_are_read_only()
    {
        var contents = BackupReader.Load(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)), WorkDir);

        var dict = Assert.IsAssignableFrom<IDictionary<string, RecordStatus>>(contents.Records);
        Assert.True(dict.IsReadOnly);
    }

    [Fact]
    public void Successful_load_leaves_no_temporary_files()
    {
        BackupReader.Load(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)), WorkDir);

        AssertNoFilesLeft();
    }

    [Fact]
    public void Read_validates_extracted_backup_and_keeps_file_until_dispose()
    {
        using var extracted = BackupReader.Extract(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)), WorkDir);

        var contents = BackupDatabaseReader.Read(extracted);

        Assert.Equal(1, contents.Count);
        Assert.Same(extracted.Manifest, contents.Manifest);
        Assert.True(File.Exists(extracted.DatabasePath));
        extracted.Dispose();
        Assert.False(File.Exists(extracted.DatabasePath)); // 読んだ後に DB を掴んでいない
    }

    [Fact]
    public void Read_does_not_modify_extracted_database()
    {
        using var extracted = BackupReader.Extract(ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done)), WorkDir);
        var before = File.ReadAllBytes(extracted.DatabasePath);

        BackupDatabaseReader.Read(extracted);

        Assert.Equal(before, File.ReadAllBytes(extracted.DatabasePath));
        Assert.Equal([Path.GetFileName(extracted.DatabasePath)], Directory.EnumerateFiles(WorkDir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Accepts_records_table_without_meta_table_and_with_extra_tables()
    {
        var db = BuildDb("""
            CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER NOT NULL CHECK (status IN (1, 3)), updated_at TEXT NOT NULL);
            CREATE TABLE something_else (x INTEGER);
            """, fill: c => Insert(c, "2026-11-01", 1));

        var contents = BackupReader.Load(ZipDb(db), WorkDir);

        Assert.Equal(1, contents.Count);
    }

    [Fact]
    public void Column_type_names_are_case_insensitive()
    {
        var db = BuildDb("CREATE TABLE records (date text PRIMARY KEY, status integer NOT NULL, updated_at Text NOT NULL);",
            fill: c => Insert(c, "2026-11-01", 3));

        Assert.Equal(1, BackupReader.Load(ZipDb(db), WorkDir).Count);
    }

    // ---- 旧値 2 ----

    [Fact]
    public void Legacy_status_2_is_dropped_as_unrecorded()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c =>
        {
            Insert(c, "2026-11-01", 1);
            Insert(c, "2026-11-02", 2);
            Insert(c, "2026-11-03", 3);
        });

        var contents = BackupReader.Load(ZipDb(db), WorkDir);

        Assert.Equal(
            [
                new KeyValuePair<string, RecordStatus>("2026-11-01", RecordStatus.Done),
                new KeyValuePair<string, RecordStatus>("2026-11-03", RecordStatus.Little),
            ],
            contents.Records.ToArray());
        Assert.Equal(2, contents.Count);
    }

    [Fact]
    public void First_and_last_dates_ignore_dropped_legacy_rows()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c =>
        {
            Insert(c, "2020-01-01", 2);
            Insert(c, "2026-11-01", 1);
            Insert(c, "2026-11-02", 3);
            Insert(c, "2030-01-01", 2);
        });

        var contents = BackupReader.Load(ZipDb(db), WorkDir);

        Assert.Equal(D("2026-11-01"), contents.FirstDate);
        Assert.Equal(D("2026-11-02"), contents.LastDate);
    }

    [Fact]
    public void Only_legacy_rows_yield_empty_contents()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-11-02", 2));

        var contents = BackupReader.Load(ZipDb(db), WorkDir);

        Assert.Empty(contents.Records);
        Assert.Null(contents.FirstDate);
    }

    // ---- 不正な状態・日付 ----

    [Theory]
    [InlineData(0L)]
    [InlineData(4L)]
    [InlineData(-1L)]
    [InlineData(-2L)]
    [InlineData(long.MaxValue)]
    [InlineData(258L)] // 下位バイトが 2
    public void Rejects_invalid_status_value(long status)
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c =>
        {
            Insert(c, "2026-11-01", 1);
            Insert(c, "2026-11-02", status);
        });

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
        AssertNoFilesLeft();
    }

    [Theory]
    [InlineData("text")]
    [InlineData("real")]
    [InlineData("blob")]
    public void Rejects_status_stored_with_non_integer_type(string kind)
    {
        // INTEGER 型の列でも、整数に変換できない値は TEXT / REAL / BLOB のまま入る
        object value = kind switch
        {
            "text" => "x",
            "real" => 1.5,
            _ => new byte[] { 1 },
        };
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-11-02", value));

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
    }

    [Theory]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-29")]
    [InlineData("2026-11-1")]
    [InlineData("2026/11/01")]
    [InlineData("0000-01-01")]
    [InlineData("")]
    [InlineData(" 2026-11-01")]
    [InlineData("2026-11-01 ")]
    [InlineData("２０２６-11-01")]
    [InlineData("2026-11-01T00:00")]
    public void Rejects_invalid_date_key(string date)
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c =>
        {
            Insert(c, "2026-11-01", 1);
            Insert(c, date, 3);
        });

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_invalid_date_even_on_legacy_row()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-02-30", 2));

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
    }

    [Fact]
    public void Rejects_null_date()
    {
        // TEXT PRIMARY KEY は NULL を許してしまう
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, DBNull.Value, 1));

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
    }

    [Fact]
    public void Rejects_date_stored_as_integer()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, 20261101L, 1));

        Assert.Equal(BackupError.InvalidRecords, LoadError(ZipDb(db)));
    }

    // ---- integrity_check・壊れた DB ----

    [Fact]
    public void Rejects_bytes_that_are_not_sqlite()
    {
        var db = Encoding.ASCII.GetBytes("this is not a sqlite database file, just some text....................................");

        Assert.Equal(BackupError.CorruptDatabase, LoadError(ZipDb(db, recordCount: 0)));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_database_failing_integrity_check()
    {
        var db = BuildDb(RecordsTableSql + "CREATE INDEX records_status ON records (status);", fill: c =>
        {
            using var tx = c.BeginTransaction();
            for (var i = 0; i < 2000; i++)
            {
                Insert(c, DateKey.ToKey(new DateOnly(2000, 1, 1).AddDays(i)), i % 2 == 0 ? 1 : 3);
            }
            tx.Commit();
        });
        var count = CountRows(db, _dir.Path);
        CorruptIndexRootPage(db, "records_status");

        Assert.Equal(BackupError.CorruptDatabase, LoadError(ZipDb(db, recordCount: count)));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_truncated_database()
    {
        var full = BuildDb(RecordsTableSql, fill: c =>
        {
            using var tx = c.BeginTransaction();
            for (var i = 0; i < 2000; i++)
            {
                Insert(c, DateKey.ToKey(new DateOnly(2000, 1, 1).AddDays(i)), 1);
            }
            tx.Commit();
        });
        var db = full[..(full.Length / 2)];

        Assert.Equal(BackupError.CorruptDatabase, LoadError(ZipDb(db, recordCount: 2000)));
    }

    // ---- スキーマ ----

    [Fact]
    public void Rejects_newer_schema_version_with_update_hint()
    {
        var db = BuildDb(RecordsTableSql, userVersion: RecordRepository.CurrentSchemaVersion + 1);

        var ex = Assert.Throws<BackupValidationException>(
            () => BackupReader.Load(ZipDb(db, schemaVersion: RecordRepository.CurrentSchemaVersion + 1), WorkDir));

        Assert.Equal(BackupError.NewerSchemaVersion, ex.Error);
        Assert.Contains("最新", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_schema_version_below_supported_range(int version)
    {
        var db = BuildDb(RecordsTableSql, userVersion: version);

        Assert.Equal(BackupError.InvalidSchema, LoadError(ZipDb(db)));
    }

    [Fact]
    public void Rejects_empty_database_file()
    {
        // 0 バイトのファイルは SQLite では空の DB（user_version 0、records なし）
        Assert.Equal(BackupError.InvalidSchema, LoadError(ZipDb([], recordCount: 0)));
    }

    [Fact]
    public void Rejects_manifest_schema_version_different_from_database()
    {
        var db = BuildDb(RecordsTableSql);

        Assert.Equal(BackupError.ManifestMismatch, LoadError(ZipDb(db, schemaVersion: 2)));
    }

    [Fact]
    public void Rejects_manifest_record_count_different_from_database()
    {
        var db = BuildDb(RecordsTableSql, fill: c => Insert(c, "2026-11-01", 1));

        Assert.Equal(BackupError.ManifestMismatch, LoadError(ZipDb(db, recordCount: 2)));
    }

    [Fact]
    public void Manifest_record_count_includes_legacy_rows()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c =>
        {
            Insert(c, "2026-11-01", 1);
            Insert(c, "2026-11-02", 2);
        });

        Assert.Equal(1, BackupReader.Load(ZipDb(db, recordCount: 2), WorkDir).Count);
        Assert.Equal(BackupError.ManifestMismatch, LoadError(ZipDb(db, recordCount: 1)));
    }

    [Fact]
    public void Rejects_missing_records_table()
    {
        var db = BuildDb("CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);");

        Assert.Equal(BackupError.InvalidSchema, LoadError(ZipDb(db, recordCount: 0)));
    }

    [Fact]
    public void Rejects_records_view_instead_of_table()
    {
        var db = BuildDb("""
            CREATE TABLE r2 (date TEXT PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT NOT NULL);
            CREATE VIEW records AS SELECT date, status, updated_at FROM r2;
            """);

        Assert.Equal(BackupError.InvalidSchema, LoadError(ZipDb(db, recordCount: 0)));
    }

    [Theory]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT NOT NULL, extra TEXT)")]
    [InlineData("CREATE TABLE records (day TEXT PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date INTEGER PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT, status INTEGER NOT NULL, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status TEXT NOT NULL, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT)")]
    [InlineData("CREATE TABLE records (date TEXT, status INTEGER NOT NULL, updated_at TEXT NOT NULL, PRIMARY KEY (date, status))")]
    [InlineData("CREATE TABLE records (status INTEGER NOT NULL, date TEXT PRIMARY KEY, updated_at TEXT NOT NULL)")]
    [InlineData("CREATE TABLE records (date TEXT PRIMARY KEY, status INTEGER NOT NULL, updated_at TEXT NOT NULL, s2 INTEGER GENERATED ALWAYS AS (status * 2) VIRTUAL)")]
    public void Rejects_records_table_with_unexpected_columns(string sql)
    {
        var db = BuildDb(sql);

        Assert.Equal(BackupError.InvalidSchema, LoadError(ZipDb(db, recordCount: 0)));
        AssertNoFilesLeft();
    }

    // ---- 既存データ・後始末・メッセージ ----

    [Fact]
    public void Failed_validation_does_not_change_existing_data()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        repo.Set(D("2026-11-02"), RecordStatus.Little);
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");
        var before = repo.GetAll();
        var dbBytes = File.ReadAllBytes(_dir.File("data/undeta.db3"));

        var bad = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-11-01", 4));
        Assert.Throws<BackupValidationException>(() => BackupReader.Load(ZipDb(bad), WorkDir));
        var newer = BuildDb(RecordsTableSql, userVersion: 2);
        Assert.Throws<BackupValidationException>(() => BackupReader.Load(ZipDb(newer, schemaVersion: 2), WorkDir));

        Assert.Equal(before, repo.GetAll());
        Assert.Equal("2026-10-01T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(dbBytes, File.ReadAllBytes(_dir.File("data/undeta.db3")));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Structural_errors_from_extract_still_surface_through_load()
    {
        var path = _dir.File("not.zip");
        File.WriteAllText(path, "not a zip");

        Assert.Equal(BackupError.NotZip, LoadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Error_message_does_not_contain_record_values()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-11-01", 4));

        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Load(ZipDb(db), WorkDir));

        Assert.DoesNotContain("2026", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("4", ex.Message, StringComparison.Ordinal);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public void Error_message_for_invalid_date_does_not_contain_value()
    {
        var db = BuildDb(LooseRecordsTableSql, fill: c => Insert(c, "2026-02-30", 1));

        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Load(ZipDb(db), WorkDir));

        Assert.DoesNotContain("2026-02-30", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-02-30", ex.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BackupError.CorruptDatabase)]
    [InlineData(BackupError.NewerSchemaVersion)]
    [InlineData(BackupError.InvalidSchema)]
    [InlineData(BackupError.ManifestMismatch)]
    [InlineData(BackupError.InvalidRecords)]
    public void Each_new_error_has_its_own_message(BackupError error)
    {
        var message = new BackupValidationException(error).Message;

        Assert.NotEqual(new BackupValidationException((BackupError)(-1)).Message, message);
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    // ---- 補助 ----

    /// <summary>索引のルートページの種別バイトを壊す（テーブルの中身は読めるが integrity_check は通らない）。</summary>
    private void CorruptIndexRootPage(byte[] db, string indexName)
    {
        var path = _dir.File("inspect-" + Guid.NewGuid().ToString("N") + ".db3");
        File.WriteAllBytes(path, db);
        long rootPage;
        long pageSize;
        using (var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT rootpage FROM sqlite_master WHERE name = $n";
            cmd.Parameters.AddWithValue("$n", indexName);
            rootPage = (long)cmd.ExecuteScalar()!;
            cmd.CommandText = "PRAGMA page_size";
            pageSize = (long)cmd.ExecuteScalar()!;
        }
        File.Delete(path);

        var offset = (int)((rootPage - 1) * pageSize);
        for (var i = 0; i < 16; i++)
        {
            db[offset + i] = 0xFF;
        }
    }

    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
