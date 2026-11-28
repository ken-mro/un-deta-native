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

    /// <summary>いちばん古い記録の日。記録がなければ null（ヒートマップで戻れる年の下限に使う）。</summary>
    public DateOnly? GetOldestDate()
    {
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT min(date) FROM records";
        return cmd.ExecuteScalar() is string key ? DateKey.Parse(key) : null;
    }

    /// <summary>記録の件数。</summary>
    public int Count()
    {
        using var conn = OpenInitialized();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM records";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    // ---- 読み込み（上書き・統合） ----

    /// <summary>今の記録と読み込む記録を比べた確認用の集計。DB は変更しない。</summary>
    public ImportAnalysis AnalyzeImport(IReadOnlyDictionary<string, RecordStatus> incoming)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        return ImportMerge.Analyze(GetAll(), incoming);
    }

    /// <summary>上書き: 記録を読み込んだ内容で置き換える（1つのトランザクション。失敗したら何も変わらない）。meta は変えない。</summary>
    public void ApplyOverwrite(IReadOnlyDictionary<string, RecordStatus> incoming)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        ApplyImport(current => ImportMerge.Overwrite(current, incoming));
    }

    /// <summary>統合: 両方の記録を合わせる（1つのトランザクション。失敗したら何も変わらない）。衝突日は <paramref name="resolution"/> に従う。</summary>
    public void ApplyMerge(IReadOnlyDictionary<string, RecordStatus> incoming, ConflictResolution resolution)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        if (!Enum.IsDefined(resolution))
        {
            throw new ArgumentOutOfRangeException(nameof(resolution), "衝突時の扱いが不正です。");
        }
        ApplyImport(current => ImportMerge.Merge(current, incoming, resolution));
    }

    /// <summary>
    /// トランザクション内で今の記録を読み、<paramref name="computeTarget"/> の結果との差分（削除・追加・変更）だけを書く。
    /// 値が変わらない行の updated_at は保つ。
    /// </summary>
    private void ApplyImport(Func<IReadOnlyDictionary<string, RecordStatus>, IReadOnlyDictionary<string, RecordStatus>> computeTarget)
    {
        using var conn = OpenInitialized();
        using var tx = conn.BeginTransaction();

        IReadOnlyDictionary<string, RecordStatus> current;
        using (var read = conn.CreateCommand())
        {
            read.Transaction = tx;
            read.CommandText = "SELECT date, status FROM records ORDER BY date";
            current = ReadRecords(read);
        }

        var target = computeTarget(current);

        using (var delete = conn.CreateCommand())
        {
            delete.Transaction = tx;
            delete.CommandText = "DELETE FROM records WHERE date = $date";
            var date = delete.Parameters.Add("$date", SqliteType.Text);
            foreach (var key in current.Keys.Where(k => !target.ContainsKey(k)))
            {
                date.Value = key;
                delete.ExecuteNonQuery();
            }
        }

        using (var upsert = conn.CreateCommand())
        {
            upsert.Transaction = tx;
            upsert.CommandText = """
                INSERT INTO records (date, status, updated_at) VALUES ($date, $status, $updatedAt)
                ON CONFLICT (date) DO UPDATE SET status = excluded.status, updated_at = excluded.updated_at
                """;
            var date = upsert.Parameters.Add("$date", SqliteType.Text);
            var status = upsert.Parameters.Add("$status", SqliteType.Integer);
            upsert.Parameters.AddWithValue("$updatedAt", FormatUtc(_clock.Now));
            foreach (var (key, value) in target)
            {
                if (current.TryGetValue(key, out var existing) && existing == value)
                {
                    continue;
                }
                date.Value = key;
                status.Value = RecordStatuses.ToStoredValue(value);
                upsert.ExecuteNonQuery();
            }
        }

        tx.Commit();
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

    // ---- スナップショット（バックアップ用） ----

    /// <summary>
    /// <c>VACUUM INTO</c> で一貫した状態のコピーを <paramref name="path"/>（まだ存在しないこと）に作り、
    /// そのコピーの <c>user_version</c> と記録の件数を返す。
    /// </summary>
    internal (int SchemaVersion, int RecordCount) CreateSnapshot(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        using (var conn = OpenInitialized())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "VACUUM INTO $path";
            cmd.Parameters.AddWithValue("$path", path);
            cmd.ExecuteNonQuery();
        }

        using var snapshot = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        snapshot.Open();

        int schemaVersion;
        using (var cmd = snapshot.CreateCommand())
        {
            cmd.CommandText = "PRAGMA user_version";
            schemaVersion = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        int recordCount;
        using (var cmd = snapshot.CreateCommand())
        {
            cmd.CommandText = "SELECT count(*) FROM records";
            recordCount = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        return (schemaVersion, recordCount);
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
