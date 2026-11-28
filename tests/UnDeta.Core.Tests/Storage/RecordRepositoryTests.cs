using Microsoft.Data.Sqlite;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Storage;

/// <summary>
/// SQLite のリポジトリ。SPEC「データ」: records(date, status 1/3, updated_at)、meta(key, value)、
/// PRAGMA user_version でバージョン管理（現在 1）。テストは一時ディレクトリの DB で行う。
/// </summary>
public sealed class RecordRepositoryTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));

    public void Dispose() => _dir.Dispose();

    private string DbPath => _dir.File("undeta.db3");

    private RecordRepository Create()
    {
        var repo = new RecordRepository(DbPath, _clock);
        repo.Initialize();
        return repo;
    }

    private static DateOnly D(string key) => DateKey.Parse(key);

    private SqliteConnection OpenRaw()
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        conn.Open();
        return conn;
    }

    private long Scalar(string sql)
    {
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    // ---- スキーマ ----

    [Fact]
    public void Current_schema_version_is_1()
    {
        Assert.Equal(1, RecordRepository.CurrentSchemaVersion);
    }

    [Fact]
    public void Initialize_creates_file_and_sets_user_version()
    {
        Create();
        Assert.True(File.Exists(DbPath));
        Assert.Equal(1, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Initialize_creates_missing_directory()
    {
        var path = _dir.File(Path.Combine("sub", "dir", "undeta.db3"));
        new RecordRepository(path, _clock).Initialize();
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Initialize_creates_records_table_with_expected_columns()
    {
        Create();
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name, type, \"notnull\", pk FROM pragma_table_info('records') ORDER BY cid";
        using var reader = cmd.ExecuteReader();
        var cols = new List<(string, string, long, long)>();
        while (reader.Read())
        {
            cols.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3)));
        }
        Assert.Equal(
            [("date", "TEXT", 0L, 1L), ("status", "INTEGER", 1L, 0L), ("updated_at", "TEXT", 1L, 0L)],
            cols);
    }

    [Fact]
    public void Initialize_creates_meta_table_with_expected_columns()
    {
        Create();
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name, type, \"notnull\", pk FROM pragma_table_info('meta') ORDER BY cid";
        using var reader = cmd.ExecuteReader();
        var cols = new List<(string, string, long, long)>();
        while (reader.Read())
        {
            cols.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3)));
        }
        Assert.Equal([("key", "TEXT", 0L, 1L), ("value", "TEXT", 1L, 0L)], cols);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(-1)]
    public void Records_table_rejects_status_other_than_1_and_3(int status)
    {
        Create();
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO records(date, status, updated_at) VALUES ('2026-11-27', $s, '2026-11-27T00:00:00.000Z')";
        cmd.Parameters.AddWithValue("$s", status);
        var ex = Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
        Assert.Equal(19, ex.SqliteErrorCode); // SQLITE_CONSTRAINT
    }

    [Fact]
    public void Initialize_twice_keeps_data()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-01T00:00:00.000Z");

        var again = Create();
        Assert.Equal(RecordStatus.Done, again.Get(D("2026-11-27")));
        Assert.Equal("2026-11-01T00:00:00.000Z", again.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(1, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Initialize_rejects_newer_schema_version_without_changing_it()
    {
        using (var conn = OpenRaw())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA user_version = 2";
            cmd.ExecuteNonQuery();
        }

        var repo = new RecordRepository(DbPath, _clock);
        Assert.Throws<UnsupportedSchemaVersionException>(() => repo.Initialize());
        Assert.Equal(2, Scalar("PRAGMA user_version"));
        Assert.Equal(0, Scalar("SELECT count(*) FROM sqlite_master WHERE type = 'table'"));
    }

    [Fact]
    public void Operations_before_initialize_throw()
    {
        var repo = new RecordRepository(DbPath, _clock);
        Assert.Throws<InvalidOperationException>(() => repo.Count());
        Assert.Throws<InvalidOperationException>(() => repo.Set(D("2026-11-27"), RecordStatus.Done));
        Assert.Throws<InvalidOperationException>(() => repo.GetMeta("x"));
    }

    [Fact]
    public void Constructor_validates_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => new RecordRepository(null!, _clock));
        Assert.Throws<ArgumentException>(() => new RecordRepository("", _clock));
        Assert.Throws<ArgumentNullException>(() => new RecordRepository(DbPath, null!));
    }

    // ---- 記録 ----

    [Fact]
    public void Get_unrecorded_day_is_none()
    {
        var repo = Create();
        Assert.Equal(RecordStatus.None, repo.Get(D("2026-11-27")));
    }

    [Theory]
    [InlineData(RecordStatus.Done)]
    [InlineData(RecordStatus.Little)]
    public void Set_then_get(RecordStatus status)
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), status);
        Assert.Equal(status, repo.Get(D("2026-11-27")));
        Assert.Equal((long)status, Scalar("SELECT status FROM records WHERE date = '2026-11-27'"));
    }

    [Fact]
    public void Set_overwrites_existing_record()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.Set(D("2026-11-27"), RecordStatus.Little);
        Assert.Equal(RecordStatus.Little, repo.Get(D("2026-11-27")));
        Assert.Equal(1, repo.Count());
    }

    [Fact]
    public void Set_writes_updated_at_as_iso8601_utc()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT updated_at FROM records WHERE date = '2026-11-27'";
        // 2026-11-27 09:30:15.123 +09:00 = 2026-11-27 00:30:15.123Z
        Assert.Equal("2026-11-27T00:30:15.123Z", cmd.ExecuteScalar());
    }

    [Fact]
    public void Set_updates_updated_at_on_overwrite()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        _clock.Advance(TimeSpan.FromHours(1));
        repo.Set(D("2026-11-27"), RecordStatus.Little);
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT updated_at FROM records WHERE date = '2026-11-27'";
        Assert.Equal("2026-11-27T01:30:15.123Z", cmd.ExecuteScalar());
    }

    [Fact]
    public void Set_stores_date_as_date_key()
    {
        var repo = Create();
        repo.Set(new DateOnly(5, 1, 2), RecordStatus.Done);
        Assert.Equal(1, Scalar("SELECT count(*) FROM records WHERE date = '0005-01-02'"));
    }

    [Theory]
    [InlineData(RecordStatus.None)]
    [InlineData((RecordStatus)2)]
    [InlineData((RecordStatus)4)]
    public void Set_rejects_non_recorded_status_without_writing(RecordStatus status)
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        Assert.Throws<ArgumentOutOfRangeException>(() => repo.Set(D("2026-11-27"), status));
        Assert.Equal(RecordStatus.Done, repo.Get(D("2026-11-27")));
    }

    [Fact]
    public void Delete_removes_record()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        Assert.True(repo.Delete(D("2026-11-27")));
        Assert.Equal(RecordStatus.None, repo.Get(D("2026-11-27")));
        Assert.Equal(0, repo.Count());
    }

    [Fact]
    public void Delete_missing_record_returns_false()
    {
        var repo = Create();
        repo.Set(D("2026-11-26"), RecordStatus.Done);
        Assert.False(repo.Delete(D("2026-11-27")));
        Assert.Equal(1, repo.Count());
    }

    [Fact]
    public void Count_counts_rows()
    {
        var repo = Create();
        Assert.Equal(0, repo.Count());
        repo.Set(D("2026-11-25"), RecordStatus.Done);
        repo.Set(D("2026-11-26"), RecordStatus.Little);
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        Assert.Equal(3, repo.Count());
    }

    // ---- いちばん古い記録の日（ヒートマップで戻れる年の下限） ----

    [Fact]
    public void GetOldestDate_is_null_without_records()
    {
        var repo = Create();
        Assert.Null(repo.GetOldestDate());
    }

    [Fact]
    public void GetOldestDate_returns_the_earliest_date_regardless_of_insert_order()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.Set(D("2024-03-05"), RecordStatus.Little);
        repo.Set(D("2025-01-01"), RecordStatus.Done);

        Assert.Equal(D("2024-03-05"), repo.GetOldestDate());
    }

    [Fact]
    public void GetOldestDate_follows_deletes()
    {
        var repo = Create();
        repo.Set(D("2023-12-31"), RecordStatus.Done);
        repo.Set(D("2026-01-02"), RecordStatus.Done);

        repo.Delete(D("2023-12-31"));

        Assert.Equal(D("2026-01-02"), repo.GetOldestDate());
        repo.Delete(D("2026-01-02"));
        Assert.Null(repo.GetOldestDate());
    }

    [Fact]
    public void GetOldestDate_before_initialize_throws()
    {
        var repo = new RecordRepository(DbPath, _clock);
        Assert.Throws<InvalidOperationException>(() => repo.GetOldestDate());
    }

    [Fact]
    public void GetRange_is_inclusive_and_ordered()
    {
        var repo = Create();
        repo.Set(D("2026-10-31"), RecordStatus.Done);
        repo.Set(D("2026-11-01"), RecordStatus.Little);
        repo.Set(D("2026-11-15"), RecordStatus.Done);
        repo.Set(D("2026-11-30"), RecordStatus.Done);
        repo.Set(D("2026-12-01"), RecordStatus.Little);

        var range = repo.GetRange(D("2026-11-01"), D("2026-11-30"));

        Assert.Equal(["2026-11-01", "2026-11-15", "2026-11-30"], range.Keys);
        Assert.Equal(RecordStatus.Little, range["2026-11-01"]);
        Assert.Equal(RecordStatus.Done, range["2026-11-15"]);
    }

    [Fact]
    public void GetRange_single_day()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.Set(D("2026-11-28"), RecordStatus.Done);
        Assert.Equal(["2026-11-27"], repo.GetRange(D("2026-11-27"), D("2026-11-27")).Keys);
    }

    [Fact]
    public void GetRange_across_year_and_leap_day()
    {
        var repo = Create();
        repo.Set(D("2023-12-31"), RecordStatus.Done);
        repo.Set(D("2024-01-01"), RecordStatus.Done);
        repo.Set(D("2024-02-29"), RecordStatus.Little);
        repo.Set(D("2024-03-01"), RecordStatus.Done);
        Assert.Equal(
            ["2023-12-31", "2024-01-01", "2024-02-29"],
            repo.GetRange(D("2023-12-31"), D("2024-02-29")).Keys);
    }

    [Fact]
    public void GetRange_reversed_throws()
    {
        var repo = Create();
        Assert.Throws<ArgumentException>(() => repo.GetRange(D("2026-11-28"), D("2026-11-27")));
    }

    [Fact]
    public void GetAll_returns_every_record_in_date_order()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.Set(D("2025-01-01"), RecordStatus.Little);
        repo.Set(D("2026-02-03"), RecordStatus.Done);

        var all = repo.GetAll();

        Assert.Equal(["2025-01-01", "2026-02-03", "2026-11-27"], all.Keys);
        Assert.Equal(RecordStatus.Little, all["2025-01-01"]);
    }

    [Fact]
    public void GetAll_empty()
    {
        Assert.Empty(Create().GetAll());
    }

    [Fact]
    public void Data_persists_across_instances()
    {
        Create().Set(D("2026-11-27"), RecordStatus.Little);
        Assert.Equal(RecordStatus.Little, Create().Get(D("2026-11-27")));
    }

    [Fact]
    public void Reading_corrupted_date_throws_without_leaking_value()
    {
        var repo = Create();
        using (var conn = OpenRaw())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO records(date, status, updated_at) VALUES ('2026-13-45', 1, 'x')";
            cmd.ExecuteNonQuery();
        }
        var ex = Assert.Throws<InvalidDataException>(() => repo.GetAll());
        Assert.DoesNotContain("2026-13-45", ex.Message);
    }

    [Fact]
    public void Date_with_sql_like_text_is_never_injected()
    {
        // 日付は DateOnly で受けるので文字列は入らないが、meta のキー・値は文字列。パラメータ化を確認する
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.SetMeta("k'); DROP TABLE records; --", "v'); DROP TABLE records; --");
        Assert.Equal("v'); DROP TABLE records; --", repo.GetMeta("k'); DROP TABLE records; --"));
        Assert.Equal(1, repo.Count());
    }

    // ---- meta ----

    [Fact]
    public void Meta_missing_key_is_null()
    {
        Assert.Null(Create().GetMeta(MetaKeys.LastBackupAt));
    }

    [Fact]
    public void Meta_set_get_overwrite_delete()
    {
        var repo = Create();
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-01T00:00:00.000Z");
        Assert.Equal("2026-11-01T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));

        repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-27T00:00:00.000Z");
        Assert.Equal("2026-11-27T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(1, Scalar("SELECT count(*) FROM meta"));

        Assert.True(repo.DeleteMeta(MetaKeys.LastBackupAt));
        Assert.Null(repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.False(repo.DeleteMeta(MetaKeys.LastBackupAt));
    }

    [Fact]
    public void Meta_empty_value_and_unicode()
    {
        var repo = Create();
        repo.SetMeta("empty", "");
        repo.SetMeta("ユニコード", "うん、出た。💩");
        Assert.Equal("", repo.GetMeta("empty"));
        Assert.Equal("うん、出た。💩", repo.GetMeta("ユニコード"));
    }

    [Fact]
    public void Meta_does_not_affect_records()
    {
        var repo = Create();
        repo.SetMeta("a", "b");
        Assert.Equal(0, repo.Count());
    }

    [Fact]
    public void Meta_validates_arguments()
    {
        var repo = Create();
        Assert.Throws<ArgumentNullException>(() => repo.GetMeta(null!));
        Assert.Throws<ArgumentException>(() => repo.GetMeta(""));
        Assert.Throws<ArgumentNullException>(() => repo.SetMeta("k", null!));
        Assert.Throws<ArgumentException>(() => repo.SetMeta("", "v"));
        Assert.Throws<ArgumentException>(() => repo.DeleteMeta(""));
    }

    [Fact]
    public void Last_backup_at_key_name()
    {
        Assert.Equal("last_backup_at", MetaKeys.LastBackupAt);
    }

    [Fact]
    public void Database_file_is_not_left_locked_after_operations()
    {
        var repo = Create();
        repo.Set(D("2026-11-27"), RecordStatus.Done);
        repo.GetAll();
        // 接続を残していなければ、ファイルを移動・削除できる（復元でファイルを差し替えるため）
        File.Move(DbPath, DbPath + ".moved");
        Assert.True(File.Exists(DbPath + ".moved"));
    }
}
