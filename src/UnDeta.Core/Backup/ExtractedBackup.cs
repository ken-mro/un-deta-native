namespace UnDeta.Core.Backup;

/// <summary>
/// 構造・manifest・SHA-256 の検証に通ったバックアップ。<see cref="DatabasePath"/> は作業ディレクトリの一時ファイルで、
/// <see cref="Dispose"/> で消す（中身の DB の検証はまだ済んでいない）。
/// </summary>
public sealed class ExtractedBackup : IDisposable
{
    internal ExtractedBackup(BackupManifest manifest, string databasePath)
    {
        Manifest = manifest;
        DatabasePath = databasePath;
    }

    public BackupManifest Manifest { get; }

    /// <summary>取り出した DB スナップショットの一時ファイル（エントリ名は使わずに作った名前）。</summary>
    public string DatabasePath { get; }

    /// <summary>
    /// 一時ファイルと、SQLite が横に作りうるファイル（細工された DB が WAL のときの -wal / -shm、-journal）を消す。
    /// 読み取り専用で開いても WAL の DB では -shm / -wal が作られ、閉じても残ることがある。
    /// </summary>
    public void Dispose()
    {
        BackupExporter.TryDelete(DatabasePath);
        foreach (var suffix in SidecarSuffixes)
        {
            BackupExporter.TryDelete(DatabasePath + suffix);
        }
    }

    private static readonly string[] SidecarSuffixes = ["-wal", "-shm", "-journal"];
}
