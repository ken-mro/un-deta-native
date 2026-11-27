using Microsoft.Data.Sqlite;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Storage;

/// <summary>
/// 読み込んだ記録の「上書き」「統合」を DB に1つのトランザクションで適用する（SPEC「バックアップ」の復元）。
/// 途中で失敗したら何も変わらないこと。変わらない行の updated_at は保つ。meta には触れない。
/// </summary>
public sealed class RecordImportApplyTests : IDisposable
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => _dir.Dispose();

    private string DbPath => _dir.File("undeta.db3");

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

    private SqliteConnection OpenRaw()
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        conn.Open();
        return conn;
    }

    private void Exec(string sql)
    {
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private Dictionary<string, string> UpdatedAt()
    {
        using var conn = OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT date, updated_at FROM records";
        using var reader = cmd.ExecuteReader();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read())
        {
            result[reader.GetString(0)] = reader.GetString(1);
        }
        return result;
    }

    // ---- 確認用の集計 ----

    [Fact]
    public void AnalyzeImport_compares_with_current_records()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Done));

        var a = repo.AnalyzeImport(R(("2026-11-02", Little), ("2026-11-03", Little), ("2026-11-04", Done)));

        Assert.Equal(new ImportAnalysis(1, 1, [new RecordConflict("2026-11-03", Done, Little)], 1), a);
    }

    [Fact]
    public void AnalyzeImport_does_not_change_the_db()
    {
        var repo = CreateWith(("2026-11-01", Done));
        repo.AnalyzeImport(R(("2026-11-01", Little), ("2026-11-02", Done)));
        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
    }

    // ---- 上書き ----

    [Fact]
    public void ApplyOverwrite_replaces_all_records()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));

        repo.ApplyOverwrite(R(("2026-11-02", Done), ("2026-11-03", Little)));

        Assert.Equal(R(("2026-11-02", Done), ("2026-11-03", Little)), repo.GetAll());
    }

    [Fact]
    public void ApplyOverwrite_with_empty_incoming_clears_records()
    {
        var repo = CreateWith(("2026-11-01", Done));
        repo.ApplyOverwrite(R());
        Assert.Equal(0, repo.Count());
    }

    [Fact]
    public void ApplyOverwrite_keeps_meta()
    {
        var repo = CreateWith(("2026-11-01", Done));
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-01T00:00:00.000Z");

        repo.ApplyOverwrite(R(("2026-11-05", Little)));

        Assert.Equal("2026-11-01T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
    }

    [Fact]
    public void ApplyOverwrite_sets_updated_at_only_for_changed_rows()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        _clock.Advance(TimeSpan.FromHours(2));

        repo.ApplyOverwrite(R(("2026-11-01", Done), ("2026-11-02", Done), ("2026-11-03", Little)));

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["2026-11-01"] = "2026-11-27T09:00:00.000Z",
                ["2026-11-02"] = "2026-11-27T11:00:00.000Z",
                ["2026-11-03"] = "2026-11-27T11:00:00.000Z",
            },
            UpdatedAt());
    }

    // ---- 統合 ----

    [Fact]
    public void ApplyMerge_prefer_incoming()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));

        repo.ApplyMerge(R(("2026-11-02", Done), ("2026-11-03", Little)), ConflictResolution.PreferIncoming);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Done), ("2026-11-03", Little)), repo.GetAll());
    }

    [Fact]
    public void ApplyMerge_prefer_current()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));

        repo.ApplyMerge(R(("2026-11-02", Done), ("2026-11-03", Little)), ConflictResolution.PreferCurrent);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Little)), repo.GetAll());
    }

    [Fact]
    public void ApplyMerge_with_empty_incoming_changes_nothing()
    {
        var repo = CreateWith(("2026-11-01", Done));
        var before = UpdatedAt();
        _clock.Advance(TimeSpan.FromHours(1));

        repo.ApplyMerge(R(), ConflictResolution.PreferIncoming);

        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
        Assert.Equal(before, UpdatedAt());
    }

    [Fact]
    public void ApplyMerge_keeps_updated_at_of_unchanged_rows()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        _clock.Advance(TimeSpan.FromHours(3));

        repo.ApplyMerge(R(("2026-11-01", Done), ("2026-11-02", Done), ("2026-11-04", Done)), ConflictResolution.PreferCurrent);

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["2026-11-01"] = "2026-11-27T09:00:00.000Z",
                ["2026-11-02"] = "2026-11-27T09:00:00.000Z",
                ["2026-11-04"] = "2026-11-27T12:00:00.000Z",
            },
            UpdatedAt());
    }

    [Fact]
    public void ApplyMerge_rejects_undefined_resolution_without_changes()
    {
        var repo = CreateWith(("2026-11-01", Done));
        Assert.Throws<ArgumentOutOfRangeException>(() => repo.ApplyMerge(R(("2026-11-02", Done)), (ConflictResolution)7));
        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
    }

    // ---- 不正な入力・途中の失敗 ----

    [Fact]
    public void Apply_rejects_invalid_input_without_changes()
    {
        var repo = CreateWith(("2026-11-01", Done));

        Assert.Throws<ArgumentException>(() => repo.ApplyOverwrite(R(("2026-11-02", Done), ("2026-02-30", Done))));
        Assert.Throws<ArgumentException>(() => repo.ApplyOverwrite(R(("2026-11-02", RecordStatus.None))));
        Assert.Throws<ArgumentException>(() => repo.ApplyMerge(R(("2026-11-02", (RecordStatus)2)), ConflictResolution.PreferIncoming));
        Assert.Throws<ArgumentException>(() => repo.AnalyzeImport(R(("bad", Done))));

        Assert.Equal(R(("2026-11-01", Done)), repo.GetAll());
    }

    [Fact]
    public void ApplyOverwrite_rolls_back_everything_when_a_write_fails_midway()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        var before = UpdatedAt();
        Exec("CREATE TRIGGER fail_insert BEFORE INSERT ON records WHEN NEW.date = '2026-11-20' BEGIN SELECT RAISE(ABORT, 'boom'); END;");

        Assert.Throws<SqliteException>(() =>
            repo.ApplyOverwrite(R(("2026-11-02", Done), ("2026-11-10", Done), ("2026-11-20", Little))));

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), repo.GetAll());
        Assert.Equal(before, UpdatedAt());
    }

    [Fact]
    public void ApplyMerge_rolls_back_everything_when_a_write_fails_midway()
    {
        var repo = CreateWith(("2026-11-01", Done), ("2026-11-02", Little));
        Exec("CREATE TRIGGER fail_insert BEFORE INSERT ON records WHEN NEW.date = '2026-11-20' BEGIN SELECT RAISE(ABORT, 'boom'); END;");

        Assert.Throws<SqliteException>(() =>
            repo.ApplyMerge(R(("2026-11-02", Done), ("2026-11-10", Done), ("2026-11-20", Little)), ConflictResolution.PreferIncoming));

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), repo.GetAll());
    }

    [Fact]
    public void Apply_requires_initialize()
    {
        var repo = new RecordRepository(DbPath, _clock);
        Assert.Throws<InvalidOperationException>(() => repo.ApplyOverwrite(R()));
        Assert.Throws<InvalidOperationException>(() => repo.ApplyMerge(R(), ConflictResolution.PreferCurrent));
        Assert.Throws<InvalidOperationException>(() => repo.AnalyzeImport(R()));
    }

    [Fact]
    public void Apply_rejects_null()
    {
        var repo = CreateWith();
        Assert.Throws<ArgumentNullException>(() => repo.ApplyOverwrite(null!));
        Assert.Throws<ArgumentNullException>(() => repo.ApplyMerge(null!, ConflictResolution.PreferCurrent));
        Assert.Throws<ArgumentNullException>(() => repo.AnalyzeImport(null!));
    }

    [Fact]
    public void Db_file_is_not_held_after_apply()
    {
        var repo = CreateWith(("2026-11-01", Done));
        repo.ApplyMerge(R(("2026-11-02", Little)), ConflictResolution.PreferIncoming);
        var moved = _dir.File("moved.db3");
        File.Move(DbPath, moved);
        Assert.True(File.Exists(moved));
    }
}
