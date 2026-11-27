using Microsoft.Data.Sqlite;

namespace UnDeta.Core.Storage;

/// <summary>
/// <c>PRAGMA user_version</c> による移行。未適用の移行を1段ずつ、それぞれ1つのトランザクションで適用する。
/// 途中で失敗したら、その段はロールバックされ、直前の段までのバージョンで残る。
/// </summary>
public static class SchemaMigrator
{
    /// <summary>DB の <c>user_version</c> を読む。</summary>
    public static long ReadUserVersion(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "PRAGMA user_version";
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 移行を適用し、適用した段数を返す。<paramref name="migrations"/> は 1 から連番であること。
    /// DB のバージョンが負、または最新より新しければ <see cref="UnsupportedSchemaVersionException"/>（何も変更しない）。
    /// </summary>
    public static int Migrate(SqliteConnection connection, IReadOnlyList<SchemaMigration> migrations)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(migrations);
        ValidateSequence(migrations);

        var latest = migrations[^1].Version;
        var current = ReadUserVersion(connection);
        if (current < 0 || current > latest)
        {
            throw new UnsupportedSchemaVersionException(current, latest);
        }

        var applied = 0;
        foreach (var migration in migrations)
        {
            if (migration.Version <= current)
            {
                continue;
            }

            using var tx = connection.BeginTransaction();
            using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = migration.Sql;
                cmd.ExecuteNonQuery();
            }

            if (ReadUserVersion(connection, tx) != migration.Version)
            {
                tx.Rollback();
                throw new InvalidOperationException("移行の SQL が user_version を設定していません。");
            }

            tx.Commit();
            applied++;
        }

        return applied;
    }

    private static void ValidateSequence(IReadOnlyList<SchemaMigration> migrations)
    {
        if (migrations.Count == 0)
        {
            throw new ArgumentException("移行が1つもありません。", nameof(migrations));
        }

        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i] is null || migrations[i].Version != i + 1 || string.IsNullOrWhiteSpace(migrations[i].Sql))
            {
                throw new ArgumentException("移行は 1 から連番で並べてください。", nameof(migrations));
            }
        }
    }
}
