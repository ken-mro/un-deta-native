using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Backup;

/// <summary>
/// バックアップ ZIP の書き出し（SPEC「バックアップ」）。
/// DB は <c>VACUUM INTO</c> で一時ファイルにスナップショットを作ってから入れる（使用中の DB ファイルを直接入れない）。
/// ZIP は同じディレクトリの一時ファイルに書いてから置き換えるので、失敗しても既存のファイルは残る。
/// </summary>
public sealed class BackupExporter
{
    /// <summary>作業用の一時ファイル（スナップショット・書きかけの ZIP）の接頭辞。</summary>
    public const string WorkFilePrefix = "undeta-work-";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly RecordRepository _repository;
    private readonly IClock _clock;
    private readonly string _appVersion;

    public BackupExporter(RecordRepository repository, IClock clock, string appVersion)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentException.ThrowIfNullOrEmpty(appVersion);

        _repository = repository;
        _clock = clock;
        _appVersion = appVersion;
    }

    /// <summary>
    /// 「バックアップを作成」: <paramref name="outputDirectory"/>（<c>FileSystem.CacheDirectory</c> など）に
    /// <c>undeta-backup-YYYYMMDD-HHmmss.zip</c> を書き、成功したら <see cref="MetaKeys.LastBackupAt"/> を更新する。
    /// </summary>
    public BackupResult Export(string outputDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(outputDirectory);

        var now = _clock.Now;
        var result = Write(Path.Combine(outputDirectory, BackupFormat.FileNameFor(now)), now);
        _repository.SetMeta(MetaKeys.LastBackupAt, result.Manifest.CreatedAt);
        return result;
    }

    /// <summary>
    /// 指定したパスに同じ形式で書く（あれば置き換える）。<see cref="MetaKeys.LastBackupAt"/> は変えない
    /// （復元前の自動退避 before-restore.zip などで使う）。
    /// </summary>
    public BackupResult WriteTo(string zipPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(zipPath);
        return Write(zipPath, _clock.Now);
    }

    /// <summary>
    /// 書き出した ZIP と作業用の一時ファイルの残りを消す（共有後や次回起動時に、書き出し先のキャッシュディレクトリに対して呼ぶ）。
    /// 消したファイル数を返す。ディレクトリやほかのファイルには触れない。
    /// </summary>
    public static int DeleteTemporaryFiles(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var path in Directory.EnumerateFiles(directory))
        {
            var name = Path.GetFileName(path);
            var isExport = name.StartsWith(BackupFormat.FileNamePrefix, StringComparison.Ordinal)
                && name.EndsWith(BackupFormat.FileNameExtension, StringComparison.Ordinal);
            var isWork = name.StartsWith(WorkFilePrefix, StringComparison.Ordinal);
            if ((isExport || isWork) && TryDelete(path))
            {
                deleted++;
            }
        }
        return deleted;
    }

    private BackupResult Write(string zipPath, DateTimeOffset now)
    {
        var fullPath = Path.GetFullPath(zipPath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("書き出し先のパスが不正です。", nameof(zipPath));

        var id = Guid.NewGuid().ToString("N");
        var snapshotPath = Path.Combine(directory, WorkFilePrefix + id + ".db3");
        var partialPath = Path.Combine(directory, WorkFilePrefix + id + ".zip.tmp");

        try
        {
            Directory.CreateDirectory(directory);

            var (schemaVersion, recordCount) = _repository.CreateSnapshot(snapshotPath);
            var manifest = new BackupManifest(
                BackupFormat.Format,
                BackupFormat.FormatVersion,
                schemaVersion,
                RecordRepository.FormatUtc(now),
                _appVersion,
                recordCount,
                Describe(snapshotPath));

            WriteZip(partialPath, manifest, snapshotPath);
            File.Move(partialPath, fullPath, overwrite: true);

            return new BackupResult(fullPath, Path.GetFileName(fullPath), manifest);
        }
        finally
        {
            TryDelete(snapshotPath);
            TryDelete(partialPath);
        }
    }

    private static BackupFileEntry Describe(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hash = SHA256.HashData(stream);
        return new BackupFileEntry(Convert.ToHexStringLower(hash), stream.Length);
    }

    private static void WriteZip(string path, BackupManifest manifest, string snapshotPath)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);

        var manifestEntry = zip.CreateEntry(BackupFormat.ManifestEntryName, CompressionLevel.Optimal);
        using (var stream = manifestEntry.Open())
        {
            var bytes = Utf8NoBom.GetBytes(manifest.ToJson());
            stream.Write(bytes);
        }

        var dbEntry = zip.CreateEntry(BackupFormat.DatabaseEntryName, CompressionLevel.Optimal);
        using (var stream = dbEntry.Open())
        using (var snapshot = new FileStream(snapshotPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            snapshot.CopyTo(stream);
        }
    }

    internal static bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }
            File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
