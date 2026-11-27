using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Data.Sqlite;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Backup;

/// <summary>
/// 取り出したバックアップの DB の検証と読み込み（SPEC「バックアップ」の復元）。DB も信頼できない入力として扱う:
/// 読み取り専用で開き（<c>trusted_schema</c> は OFF）、<c>PRAGMA integrity_check</c> が ok、<c>user_version</c> が対応範囲、
/// manifest の <c>schemaVersion</c> / <c>recordCount</c> と一致、<c>records</c> が普通のテーブルで列が想定どおり、
/// 全行の日付が正しい <c>YYYY-MM-DD</c>（TEXT）、状態が 1 / 3（INTEGER）であることを確かめる。旧値 2 は未記録として捨てる。
/// 問題があれば <see cref="BackupValidationException"/>（メッセージ・内側の例外に記録データを含めない）。既存のデータには触れない。
/// </summary>
public static class BackupDatabaseReader
{
    /// <summary>records の列（名前・型・NOT NULL・主キーの位置）。この順で並ぶこと。</summary>
    private static readonly (string Name, string Type, bool NotNull, int PrimaryKey)[] ExpectedColumns =
    [
        ("date", "TEXT", false, 1),
        ("status", "INTEGER", true, 0),
        ("updated_at", "TEXT", true, 0),
    ];

    /// <summary>
    /// <paramref name="extracted"/> の DB を検証して記録を読む。DB のファイルは変更せず、読み終えたら掴まない
    /// （消すのは呼び出し側の <see cref="ExtractedBackup.Dispose"/>）。
    /// </summary>
    public static BackupContents Read(ExtractedBackup extracted)
    {
        ArgumentNullException.ThrowIfNull(extracted);
        return Read(extracted.DatabasePath, extracted.Manifest);
    }

    private static BackupContents Read(string databasePath, BackupManifest manifest)
    {
        try
        {
            using var conn = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString());
            conn.Open();
            Execute(conn, "PRAGMA trusted_schema = OFF");

            CheckIntegrity(conn);
            CheckSchemaVersion(conn, manifest);
            CheckRecordsTable(conn);
            return ReadRecords(conn, manifest);
        }
        catch (SqliteException ex)
        {
            // SQLite のメッセージは値を含まない（ファイルが壊れている・DB ではない など）
            throw new BackupValidationException(BackupError.CorruptDatabase, ex);
        }
    }

    private static void CheckIntegrity(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check";
        using var reader = cmd.ExecuteReader();
        var ok = reader.Read()
            && !reader.IsDBNull(0)
            && string.Equals(reader.GetString(0), "ok", StringComparison.Ordinal)
            && !reader.Read();
        if (!ok)
        {
            throw new BackupValidationException(BackupError.CorruptDatabase);
        }
    }

    private static void CheckSchemaVersion(SqliteConnection conn, BackupManifest manifest)
    {
        var version = ScalarInt64(conn, "PRAGMA user_version");
        if (version > RecordRepository.CurrentSchemaVersion)
        {
            throw new BackupValidationException(BackupError.NewerSchemaVersion);
        }
        if (version < 1)
        {
            throw new BackupValidationException(BackupError.InvalidSchema);
        }
        if (version != manifest.SchemaVersion)
        {
            throw new BackupValidationException(BackupError.ManifestMismatch);
        }
    }

    /// <summary>records が（ビュー・仮想テーブルではない）普通のテーブルで、列が想定どおり（隠し列・生成列なし）。</summary>
    private static void CheckRecordsTable(SqliteConnection conn)
    {
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT type FROM pragma_table_list WHERE schema = 'main' AND name = 'records' COLLATE NOCASE";
            if (cmd.ExecuteScalar() is not string type || !string.Equals(type, "table", StringComparison.Ordinal))
            {
                throw new BackupValidationException(BackupError.InvalidSchema);
            }
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT name, type, \"notnull\", pk, hidden FROM pragma_table_xinfo('records') ORDER BY cid";
            using var reader = cmd.ExecuteReader();
            var index = 0;
            while (reader.Read())
            {
                if (index >= ExpectedColumns.Length)
                {
                    throw new BackupValidationException(BackupError.InvalidSchema);
                }

                var (name, type, notNull, primaryKey) = ExpectedColumns[index];
                var matches = string.Equals(reader.GetString(0), name, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(reader.GetString(1), type, StringComparison.OrdinalIgnoreCase)
                    && (!notNull || reader.GetInt64(2) == 1)
                    && reader.GetInt64(3) == primaryKey
                    && reader.GetInt64(4) == 0;
                if (!matches)
                {
                    throw new BackupValidationException(BackupError.InvalidSchema);
                }
                index++;
            }

            if (index != ExpectedColumns.Length)
            {
                throw new BackupValidationException(BackupError.InvalidSchema);
            }
        }
    }

    private static BackupContents ReadRecords(SqliteConnection conn, BackupManifest manifest)
    {
        var records = new SortedDictionary<string, RecordStatus>(StringComparer.Ordinal);
        long rows = 0;

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT typeof(date), date, typeof(status), status FROM records";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows++;
                if (!string.Equals(reader.GetString(0), "text", StringComparison.Ordinal)
                    || !string.Equals(reader.GetString(2), "integer", StringComparison.Ordinal))
                {
                    throw new BackupValidationException(BackupError.InvalidRecords);
                }

                var key = reader.GetString(1);
                if (!DateKey.IsValid(key) || !TryReadStatus(reader.GetInt64(3), out var status))
                {
                    throw new BackupValidationException(BackupError.InvalidRecords);
                }
                if (RecordStatuses.IsRecorded(status))
                {
                    records[key] = status;
                }
            }
        }

        if (rows != manifest.RecordCount)
        {
            throw new BackupValidationException(BackupError.ManifestMismatch);
        }

        DateOnly? first = records.Count > 0 ? DateKey.Parse(records.Keys.First()) : null;
        DateOnly? last = records.Count > 0 ? DateKey.Parse(records.Keys.Last()) : null;
        return new BackupContents(manifest, new ReadOnlyDictionary<string, RecordStatus>(records), first, last);
    }

    /// <summary>DB の状態値: 1 / 3 は記録、旧値 2 は未記録（捨てる）、それ以外（0 を含む）は不正。</summary>
    private static bool TryReadStatus(long raw, out RecordStatus status)
    {
        if (raw == RecordStatuses.LegacyNotYet)
        {
            status = RecordStatus.None;
            return true;
        }
        if (RecordStatuses.IsValidStoredValue(raw))
        {
            status = RecordStatuses.FromStoredValue(raw);
            return true;
        }
        status = RecordStatus.None;
        return false;
    }

    private static void Execute(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static long ScalarInt64(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }
}
