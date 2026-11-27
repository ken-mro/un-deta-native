using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Data.Sqlite;
using UnDeta.Core.Records;
using UnDeta.Core.Time;

namespace UnDeta.Core.Storage;

/// <summary>
/// 記録と meta の SQLite リポジトリ（SPEC「データ」）。
/// 操作ごとに接続を開いて閉じる（接続プールを使わない）ため、操作の合間は DB ファイルを掴まない
/// （復元でファイルを差し替えられるようにする）。SQL はすべてパラメータ化し、書き込みはトランザクションで行う。
/// 例外メッセージに日付・状態（記録データ）を含めない。
/// </summary>
public sealed class RecordRepository
{
    /// <summary>このアプリのスキーマバージョン（<c>PRAGMA user_version</c>）。</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>スキーマの移行。1 から連番で、最後が <see cref="CurrentSchemaVersion"/>。</summary>
    public static IReadOnlyList<SchemaMigration> Migrations { get; } = new ReadOnlyCollection<SchemaMigration>(
    [
        new SchemaMigration(1, """
            CREATE TABLE records (
                date TEXT PRIMARY KEY,
                status INTEGER NOT NULL CHECK (status IN (1, 3)),
                updated_at TEXT NOT NULL
            );
            CREATE TABLE meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            PRAGMA user_version = 1;
            """),
    ]);

    private readonly string _connectionString;
    private readonly string _databasePath;
    private readonly IClock _clock;
    private bool _initialized;

    public RecordRepository(string databasePath, IClock clock)
    {
        ArgumentException.ThrowIfNullOrEmpty(databasePath);
        ArgumentNullException.ThrowIfNull(clock);

        _databasePath = databasePath;
        _clock = clock;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString();
    }

    /// <summary>
    /// DB を開き（なければ作り）、スキーマを最新にする。何度呼んでもよい。
    /// 新しいアプリで作られた DB なら <see cref="UnsupportedSchemaVersionException"/>（何も変更しない）。
    /// </summary>
    public void Initialize()
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(_databasePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var conn = Open();
        SchemaMigrator.Migrate(conn, Migrations);
        _initialized = true;
    }

    // ---- 記録 ----

    /// <summary>その日の記録。なければ <see cref="RecordStatus.None"/>。</summary>
    public RecordStatus Get(DateOnly date)
    {
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT status FROM records WHERE date = $date";
        cmd.Parameters.AddWithValue("$date", DateKey.ToKey(date));
        var value = cmd.ExecuteScalar();
        return value is null ? RecordStatus.None : ToStatus(Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    /// <summary>その日の記録を設定（上書き）する。「出た」「ちょっと出た」以外は <see cref="ArgumentOutOfRangeException"/>。</summary>
    public void Set(DateOnly date, RecordStatus status)
    {
        var stored = RecordStatuses.ToStoredValue(status);
        using var conn = OpenInitialized();
        using var tx = conn.BeginTransaction();
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO records (date, status, updated_at) VALUES ($date, $status, $updatedAt)
                ON CONFLICT (date) DO UPDATE SET status = excluded.status, updated_at = excluded.updated_at
                """;
            cmd.Parameters.AddWithValue("$date", DateKey.ToKey(date));
            cmd.Parameters.AddWithValue("$status", stored);
            cmd.Parameters.AddWithValue("$updatedAt", FormatUtc(_clock.Now));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>その日の記録を消す。消したら true、もともとなければ false。</summary>
    public bool Delete(DateOnly date)
    {
        using var conn = OpenInitialized();
        using var tx = conn.BeginTransaction();
        int affected;
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM records WHERE date = $date";
            cmd.Parameters.AddWithValue("$date", DateKey.ToKey(date));
            affected = cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return affected > 0;
    }

    /// <summary><paramref name="from"/>〜<paramref name="to"/>（両端を含む）の記録を日付順に返す。</summary>
    public IReadOnlyDictionary<string, RecordStatus> GetRange(DateOnly from, DateOnly to)
    {
        if (from > to)
        {
            throw new ArgumentException("期間の開始が終了より後です。", nameof(from));
        }

        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT date, status FROM records WHERE date >= $from AND date <= $to ORDER BY date";
        cmd.Parameters.AddWithValue("$from", DateKey.ToKey(from));
        cmd.Parameters.AddWithValue("$to", DateKey.ToKey(to));
        return ReadRecords(cmd);
    }

    /// <summary>すべての記録を日付順に返す。</summary>
    public IReadOnlyDictionary<string, RecordStatus> GetAll()
    {
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT date, status FROM records ORDER BY date";
        return ReadRecords(cmd);
    }

    /// <summary>記録の件数。</summary>
    public int Count()
    {
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM records";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    // ---- meta ----

    /// <summary>meta の値。なければ null。</summary>
    public string? GetMeta(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM meta WHERE key = $key";
        cmd.Parameters.AddWithValue("$key", key);
        return cmd.ExecuteScalar() as string;
    }

    /// <summary>meta の値を設定（上書き）する。</summary>
    public void SetMeta(string key, string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(value);
        using var conn = OpenInitialized();
        using var tx = conn.BeginTransaction();
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO meta (key, value) VALUES ($key, $value)
                ON CONFLICT (key) DO UPDATE SET value = excluded.value
                """;
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$value", value);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>meta の値を消す。消したら true。</summary>
    public bool DeleteMeta(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        using var conn = OpenInitialized();
        using var tx = conn.BeginTransaction();
        int affected;
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM meta WHERE key = $key";
            cmd.Parameters.AddWithValue("$key", key);
            affected = cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return affected > 0;
    }

    // ---- 内部 ----

    /// <summary>ISO 8601 UTC（JavaScript の toISOString と同じ形式）。</summary>
    internal static string FormatUtc(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'", CultureInfo.InvariantCulture);

    /// <summary>接続を開く（後続の統合・バックアップ処理でも使う）。</summary>
    internal SqliteConnection OpenInitialized()
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("Initialize を先に呼んでください。");
        }
        return Open();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static IReadOnlyDictionary<string, RecordStatus> ReadRecords(SqliteCommand cmd)
    {
        var result = new SortedDictionary<string, RecordStatus>(StringComparer.Ordinal);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var key = reader.GetString(0);
            if (!DateKey.IsValid(key))
            {
                throw new InvalidDataException("DB に不正な日付が含まれています。");
            }
            result[key] = ToStatus(reader.GetInt64(1));
        }
        return new ReadOnlyDictionary<string, RecordStatus>(result);
    }

    private static RecordStatus ToStatus(long raw) =>
        RecordStatuses.IsValidStoredValue(raw)
            ? RecordStatuses.FromStoredValue(raw)
            : throw new InvalidDataException("DB に不正な状態値が含まれています。");
}
