using Microsoft.Data.Sqlite;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;

namespace UnDeta.Core.Backup;

/// <summary>
/// 復元の適用（SPEC「バックアップ」）。適用前に今の DB を
/// <c>AppDataDirectory/backups/before-restore.zip</c>（最新1つだけ、書き出しと同じ形式）に退避してから、
/// 1つのトランザクションで上書き／統合する。
/// <list type="bullet">
/// <item>入力の検証は退避の前（不正な入力で前回の退避を上書きしない）</item>
/// <item>退避に失敗したら適用せず <see cref="SafetyBackupException"/>（前回の退避はそのまま残る）</item>
/// <item>適用に失敗したらトランザクションで元に戻り、退避も残る</item>
/// </list>
/// <see cref="MetaKeys.LastBackupAt"/> は変えない。
/// </summary>
public sealed class BackupRestorer
{
    /// <summary>退避先のディレクトリ名（AppDataDirectory の下）。</summary>
    public const string SafetyBackupDirectoryName = "backups";

    /// <summary>退避ファイル名（最新1つだけ保持）。</summary>
    public const string SafetyBackupFileName = "before-restore.zip";

    private readonly RecordRepository _repository;
    private readonly BackupExporter _exporter;

    public BackupRestorer(RecordRepository repository, BackupExporter exporter, string appDataDirectory)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(exporter);

        _repository = repository;
        _exporter = exporter;
        SafetyBackupPath = Path.GetFullPath(SafetyBackupPathFor(appDataDirectory));
    }

    /// <summary><c>appDataDirectory/backups/before-restore.zip</c>。</summary>
    public static string SafetyBackupPathFor(string appDataDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(appDataDirectory);
        return Path.Combine(appDataDirectory, SafetyBackupDirectoryName, SafetyBackupFileName);
    }

    /// <summary>退避ファイルの絶対パス。</summary>
    public string SafetyBackupPath { get; }

    /// <summary>退避ファイルがあるか。</summary>
    public bool HasSafetyBackup => File.Exists(SafetyBackupPath);

    /// <summary>今の DB を退避してから、記録を <paramref name="incoming"/> で置き換える。戻り値は退避の結果。</summary>
    public BackupResult Overwrite(IReadOnlyDictionary<string, RecordStatus> incoming)
    {
        ImportMerge.Validate(incoming, nameof(incoming));

        var safety = SaveSafetyBackup();
        _repository.ApplyOverwrite(incoming);
        return safety;
    }

    /// <summary>今の DB を退避してから、記録を統合する（衝突日は <paramref name="resolution"/> に従う）。戻り値は退避の結果。</summary>
    public BackupResult Merge(IReadOnlyDictionary<string, RecordStatus> incoming, ConflictResolution resolution)
    {
        ImportMerge.Validate(incoming, nameof(incoming));
        if (!Enum.IsDefined(resolution))
        {
            throw new ArgumentOutOfRangeException(nameof(resolution), "衝突時の扱いが不正です。");
        }

        var safety = SaveSafetyBackup();
        _repository.ApplyMerge(incoming, resolution);
        return safety;
    }

    private BackupResult SaveSafetyBackup()
    {
        try
        {
            return _exporter.WriteTo(SafetyBackupPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidOperationException)
        {
            throw new SafetyBackupException(ex);
        }
    }
}
