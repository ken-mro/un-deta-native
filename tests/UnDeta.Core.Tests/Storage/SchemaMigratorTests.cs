using Microsoft.Data.Sqlite;
using UnDeta.Core.Storage;

namespace UnDeta.Core.Tests.Storage;

/// <summary>
/// user_version による移行の仕組み。各移行は1つのトランザクションで適用し、失敗したら元のバージョンのまま残す。
/// </summary>
public sealed class SchemaMigratorTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly SqliteConnection _conn;

    public SchemaMigratorTests()
    {
        _conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _dir.File("m.db3"),
            Pooling = false,
        }.ToString());
        _conn.Open();
    }

    public void Dispose()
    {
        _conn.Dispose();
        _dir.Dispose();
    }

    private long Scalar(string sql)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    private bool TableExists(string name)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = $n";
        cmd.Parameters.AddWithValue("$n", name);
        return Convert.ToInt64(cmd.ExecuteScalar()) == 1;
    }

    private static readonly SchemaMigration V1 = new(1, "CREATE TABLE a(x INTEGER); PRAGMA user_version = 1;");
    private static readonly SchemaMigration V2 = new(2, "CREATE TABLE b(y INTEGER); PRAGMA user_version = 2;");
    private static readonly SchemaMigration V3 = new(3, "CREATE TABLE c(z INTEGER); PRAGMA user_version = 3;");

    [Fact]
    public void Fresh_database_runs_all_migrations()
    {
        var applied = SchemaMigrator.Migrate(_conn, [V1, V2, V3]);
        Assert.Equal(3, Scalar("PRAGMA user_version"));
        Assert.True(TableExists("a") && TableExists("b") && TableExists("c"));
        Assert.Equal(3, applied);
    }

    [Fact]
    public void Runs_only_pending_migrations()
    {
        SchemaMigrator.Migrate(_conn, [V1]);
        var applied = SchemaMigrator.Migrate(_conn, [V1, V2, V3]);
        Assert.Equal(2, applied);
        Assert.Equal(3, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Up_to_date_does_nothing()
    {
        SchemaMigrator.Migrate(_conn, [V1, V2]);
        Assert.Equal(0, SchemaMigrator.Migrate(_conn, [V1, V2]));
        Assert.Equal(2, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Newer_database_than_app_is_rejected()
    {
        SchemaMigrator.Migrate(_conn, [V1, V2, V3]);
        var ex = Assert.Throws<UnsupportedSchemaVersionException>(() => SchemaMigrator.Migrate(_conn, [V1, V2]));
        Assert.Equal(3, ex.Version);
        Assert.Equal(2, ex.LatestSupported);
        Assert.Equal(3, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Negative_user_version_is_rejected()
    {
        using (var cmd = _conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA user_version = -1";
            cmd.ExecuteNonQuery();
        }
        Assert.Throws<UnsupportedSchemaVersionException>(() => SchemaMigrator.Migrate(_conn, [V1]));
    }

    [Fact]
    public void Failed_migration_is_rolled_back_and_earlier_ones_kept()
    {
        var broken = new SchemaMigration(2, "CREATE TABLE b(y INTEGER); PRAGMA user_version = 2; SELECT * FROM no_such_table;");
        Assert.Throws<SqliteException>(() => SchemaMigrator.Migrate(_conn, [V1, broken, V3]));
        Assert.Equal(1, Scalar("PRAGMA user_version"));
        Assert.True(TableExists("a"));
        Assert.False(TableExists("b"));
        Assert.False(TableExists("c"));
    }

    [Fact]
    public void Migration_that_does_not_set_user_version_is_rolled_back()
    {
        var forgot = new SchemaMigration(1, "CREATE TABLE a(x INTEGER);");
        Assert.Throws<InvalidOperationException>(() => SchemaMigrator.Migrate(_conn, [forgot]));
        Assert.Equal(0, Scalar("PRAGMA user_version"));
        Assert.False(TableExists("a"));
    }

    [Fact]
    public void Migrations_must_be_consecutive_from_1()
    {
        Assert.Throws<ArgumentException>(() => SchemaMigrator.Migrate(_conn, [V2]));
        Assert.Throws<ArgumentException>(() => SchemaMigrator.Migrate(_conn, [V1, V3]));
        Assert.Throws<ArgumentException>(() => SchemaMigrator.Migrate(_conn, [V2, V1]));
        Assert.Throws<ArgumentException>(() => SchemaMigrator.Migrate(_conn, []));
        Assert.Equal(0, Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void Read_user_version()
    {
        Assert.Equal(0, SchemaMigrator.ReadUserVersion(_conn));
        SchemaMigrator.Migrate(_conn, [V1, V2]);
        Assert.Equal(2, SchemaMigrator.ReadUserVersion(_conn));
    }

    [Fact]
    public void Production_migrations_are_consecutive_and_end_at_current_version()
    {
        var migrations = RecordRepository.Migrations;
        Assert.Equal(Enumerable.Range(1, migrations.Count), migrations.Select(m => m.Version));
        Assert.Equal(RecordRepository.CurrentSchemaVersion, migrations[^1].Version);
    }
}
