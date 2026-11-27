using System.IO.Compression;
using System.Security.Cryptography;

namespace UnDeta.Core.Backup;

/// <summary>
/// バックアップ ZIP の構造と manifest の検証、DB スナップショットの取り出し（SPEC「バックアップ」の復元）。
/// ZIP は信頼できない入力として扱う:
/// ファイルは 20MB まで、エントリは manifest.json と undeta.db3 の2つだけ（名前は完全一致。エントリ名を展開先のパスに使わない。暗号化の印があれば拒否）、
/// 展開サイズは宣言を信用せず読みながら上限で打ち切る、SHA-256 とサイズを manifest と照合する。
/// 既存のデータには触れない。失敗したら作業ディレクトリに一時ファイルを残さない。
/// </summary>
public static class BackupReader
{
    /// <summary>ZIP ファイルの上限（20MB）。</summary>
    public const long MaxArchiveBytes = 20L * 1024 * 1024;

    /// <summary>manifest.json の展開後の上限（64KB）。</summary>
    public const long MaxManifestBytes = 64L * 1024;

    /// <summary>undeta.db3 の展開後の上限（50MB）。</summary>
    public const long MaxDatabaseBytes = 50L * 1024 * 1024;

    private const int BufferSize = 81920;

    /// <summary>
    /// <paramref name="zipPath"/> の ZIP を検証し、DB を <paramref name="workDirectory"/>（<c>FileSystem.CacheDirectory</c> など）の
    /// 一時ファイルに取り出す。検証に失敗したら <see cref="BackupValidationException"/>。
    /// </summary>
    public static ExtractedBackup Extract(string zipPath, string workDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(zipPath);
        ArgumentException.ThrowIfNullOrEmpty(workDirectory);

        FileStream file;
        try
        {
            file = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BackupValidationException(BackupError.NotZip, ex);
        }

        using (file)
        {
            if (file.Length > MaxArchiveBytes)
            {
                throw new BackupValidationException(BackupError.FileTooLarge);
            }
            return Extract(file, workDirectory);
        }
    }

    /// <summary>
    /// <paramref name="zip"/>（<c>FilePicker</c> の結果など。シークできなくてよい）の ZIP を検証し、DB を一時ファイルに取り出す。
    /// ストリームは閉じない。長さは信用せず、読みながら 20MB で打ち切る。
    /// </summary>
    public static ExtractedBackup Extract(Stream zip, string workDirectory)
    {
        ArgumentNullException.ThrowIfNull(zip);
        ArgumentException.ThrowIfNullOrEmpty(workDirectory);

        using var buffer = ReadArchive(zip);
        using var archive = OpenArchive(buffer);
        var (manifestEntry, databaseEntry) = FindEntries(archive);

        var manifest = BackupManifest.Parse(ReadCapped(manifestEntry, MaxManifestBytes));
        var databasePath = ExtractDatabase(databaseEntry, manifest.Database, workDirectory);
        return new ExtractedBackup(manifest, databasePath);
    }

    /// <summary>
    /// <paramref name="zipPath"/> の ZIP を検証して記録を読む（<see cref="Extract(string, string)"/> → <see cref="BackupDatabaseReader.Read"/>）。
    /// 成功・失敗どちらでも作業ディレクトリに一時ファイルを残さない。検証に失敗したら <see cref="BackupValidationException"/>。
    /// </summary>
    public static BackupContents Load(string zipPath, string workDirectory)
    {
        using var extracted = Extract(zipPath, workDirectory);
        return BackupDatabaseReader.Read(extracted);
    }

    /// <summary><paramref name="zip"/>（シークできなくてよい）の ZIP を検証して記録を読む。ストリームは閉じない。</summary>
    public static BackupContents Load(Stream zip, string workDirectory)
    {
        using var extracted = Extract(zip, workDirectory);
        return BackupDatabaseReader.Read(extracted);
    }

    private static MemoryStream ReadArchive(Stream zip)
    {
        var buffer = new MemoryStream();
        try
        {
            CopyCapped(zip, buffer, MaxArchiveBytes, BackupError.FileTooLarge, onChunk: null);
            buffer.Position = 0;
            return buffer;
        }
        catch (IOException ex)
        {
            buffer.Dispose();
            throw new BackupValidationException(BackupError.NotZip, ex);
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    private static ZipArchive OpenArchive(MemoryStream buffer)
    {
        try
        {
            var archive = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);
            _ = archive.Entries.Count; // セントラルディレクトリをここで読み切る
            return archive;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new BackupValidationException(BackupError.NotZip, ex);
        }
    }

    /// <summary>エントリが名前の完全一致でちょうど2つ（重複・ディレクトリ・ほかの名前なし）であること。</summary>
    private static (ZipArchiveEntry Manifest, ZipArchiveEntry Database) FindEntries(ZipArchive archive)
    {
        ZipArchiveEntry? manifest = null;
        ZipArchiveEntry? database = null;

        foreach (var entry in archive.Entries)
        {
            if (entry.IsEncrypted)
            {
                // 書き出しは暗号化しない。暗号化の印があるエントリは読まない
                throw new BackupValidationException(BackupError.NotZip);
            }

            if (string.Equals(entry.FullName, BackupFormat.ManifestEntryName, StringComparison.Ordinal) && manifest is null)
            {
                manifest = entry;
            }
            else if (string.Equals(entry.FullName, BackupFormat.DatabaseEntryName, StringComparison.Ordinal) && database is null)
            {
                database = entry;
            }
            else
            {
                throw new BackupValidationException(BackupError.UnexpectedEntries);
            }
        }

        if (manifest is null || database is null)
        {
            throw new BackupValidationException(BackupError.UnexpectedEntries);
        }
        return (manifest, database);
    }

    private static byte[] ReadCapped(ZipArchiveEntry entry, long limit)
    {
        using var output = new MemoryStream();
        WithEntryStream(entry, input => CopyCapped(input, output, limit, BackupError.EntryTooLarge, onChunk: null));
        return output.ToArray();
    }

    /// <summary>DB を作業ディレクトリの新しい一時ファイルに書き、SHA-256 とサイズを照合する。失敗したら消す。</summary>
    private static string ExtractDatabase(ZipArchiveEntry entry, BackupFileEntry expected, string workDirectory)
    {
        var directory = Path.GetFullPath(workDirectory);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, BackupExporter.WorkFilePrefix + Guid.NewGuid().ToString("N") + ".db3");

        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long size;
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                WithEntryStream(entry, input =>
                    CopyCapped(input, output, MaxDatabaseBytes, BackupError.EntryTooLarge, hash.AppendData));
                size = output.Length;
            }

            var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (size != expected.Size || !string.Equals(actual, expected.Sha256, StringComparison.Ordinal))
            {
                throw new BackupValidationException(BackupError.ChecksumMismatch);
            }
            return path;
        }
        catch
        {
            BackupExporter.TryDelete(path);
            throw;
        }
    }

    /// <summary>エントリを開いて読む。展開・CRC の失敗は「ZIP として読めない」にする。</summary>
    private static void WithEntryStream(ZipArchiveEntry entry, Action<Stream> read)
    {
        try
        {
            using var input = entry.Open();
            read(input);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new BackupValidationException(BackupError.NotZip, ex);
        }
    }

    /// <summary>
    /// <paramref name="limit"/> バイトまでコピーする。1バイトでも超えたら <paramref name="tooLarge"/> で打ち切る
    /// （宣言サイズや Length は使わない）。
    /// </summary>
    private static void CopyCapped(Stream input, Stream output, long limit, BackupError tooLarge, Action<ReadOnlySpan<byte>>? onChunk)
    {
        var buffer = new byte[BufferSize];
        long total = 0;
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > limit)
            {
                throw new BackupValidationException(tooLarge);
            }
            output.Write(buffer, 0, read);
            onChunk?.Invoke(buffer.AsSpan(0, read));
        }
    }
}
