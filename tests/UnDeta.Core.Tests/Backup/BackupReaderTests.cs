using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// バックアップ ZIP の構造と manifest の検証、DB の取り出し（SPEC「バックアップ」の復元の検証）。
/// ZIP は信頼できない入力: エントリ名をパスに使わない、展開サイズを読みながら打ち切る、想定外のエントリは拒否。
/// </summary>
public sealed class BackupReaderTests : IDisposable
{
    private const string ValidSha = "0000000000000000000000000000000000000000000000000000000000000000";

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));

    public void Dispose() => _dir.Dispose();

    private string WorkDir
    {
        get
        {
            var path = _dir.File("work");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private static DateOnly D(string key) => DateKey.Parse(key);

    private RecordRepository CreateRepo(string name = "data/undeta.db3")
    {
        var repo = new RecordRepository(_dir.File(name), _clock);
        repo.Initialize();
        return repo;
    }

    /// <summary>書き出し機能で作った正しいバックアップ ZIP のパス。</summary>
    private string ExportValid(Action<RecordRepository>? fill = null)
    {
        var repo = CreateRepo("source/undeta.db3");
        fill?.Invoke(repo);
        var outDir = _dir.File("exported");
        Directory.CreateDirectory(outDir);
        return new BackupExporter(repo, _clock, "1.0").Export(outDir).FilePath;
    }

    private static byte[] ReadEntry(string zipPath, string name)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        using var stream = zip.GetEntry(name)!.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static string ManifestJson(
        byte[] db,
        string format = "un-deta-backup",
        string formatVersion = "1",
        string? sha = null,
        long? size = null) =>
        "{\"format\":\"" + format + "\",\"formatVersion\":" + formatVersion
        + ",\"schemaVersion\":1,\"createdAt\":\"2026-11-27T00:30:15.123Z\",\"appVersion\":\"1.0\",\"recordCount\":0,"
        + "\"files\":{\"undeta.db3\":{\"sha256\":\"" + (sha ?? Convert.ToHexStringLower(SHA256.HashData(db)))
        + "\",\"size\":" + (size ?? db.LongLength) + "}}}";

    /// <summary>任意のエントリ（名前・中身）で ZIP を作る。</summary>
    private string MakeZip(params (string Name, byte[] Data)[] entries)
    {
        var path = _dir.File("crafted-" + Guid.NewGuid().ToString("N") + ".zip");
        using (var fs = new FileStream(path, FileMode.CreateNew))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (name, data) in entries)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                using var s = entry.Open();
                s.Write(data);
            }
        }
        return path;
    }

    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    /// <summary>正しい DB と、その DB に合わせた manifest（JSON を差し替え可能）で ZIP を作る。</summary>
    private string MakeZipWithManifest(Func<byte[], string> manifest)
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        return MakeZip(("manifest.json", Utf8(manifest(db))), ("undeta.db3", db));
    }

    private BackupError ReadError(string zipPath)
    {
        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Extract(zipPath, WorkDir));
        return ex.Error;
    }

    private void AssertNoFilesLeft() => Assert.Empty(Directory.EnumerateFileSystemEntries(WorkDir));

    // ---- 正常系 ----

    [Fact]
    public void Extracts_valid_backup_and_returns_manifest()
    {
        var zipPath = ExportValid(r =>
        {
            r.Set(D("2026-11-01"), RecordStatus.Done);
            r.Set(D("2026-11-02"), RecordStatus.Little);
        });

        using var extracted = BackupReader.Extract(zipPath, WorkDir);

        Assert.Equal("un-deta-backup", extracted.Manifest.Format);
        Assert.Equal(1, extracted.Manifest.FormatVersion);
        Assert.Equal(1, extracted.Manifest.SchemaVersion);
        Assert.Equal("2026-11-27T00:30:15.123Z", extracted.Manifest.CreatedAt);
        Assert.Equal("1.0", extracted.Manifest.AppVersion);
        Assert.Equal(2, extracted.Manifest.RecordCount);
    }

    [Fact]
    public void Extracted_database_matches_zip_entry_bytes()
    {
        var zipPath = ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done));

        using var extracted = BackupReader.Extract(zipPath, WorkDir);

        Assert.Equal(ReadEntry(zipPath, "undeta.db3"), File.ReadAllBytes(extracted.DatabasePath));
        Assert.Equal(extracted.Manifest.Database.Size, new FileInfo(extracted.DatabasePath).Length);
    }

    [Fact]
    public void Extracted_database_is_in_work_directory_with_work_prefix_not_entry_name()
    {
        using var extracted = BackupReader.Extract(ExportValid(), WorkDir);

        Assert.Equal(Path.GetFullPath(WorkDir), Path.GetDirectoryName(extracted.DatabasePath));
        Assert.StartsWith(BackupExporter.WorkFilePrefix, Path.GetFileName(extracted.DatabasePath), StringComparison.Ordinal);
        Assert.NotEqual("undeta.db3", Path.GetFileName(extracted.DatabasePath));
    }

    [Fact]
    public void Dispose_deletes_extracted_database()
    {
        var extracted = BackupReader.Extract(ExportValid(), WorkDir);
        var path = extracted.DatabasePath;
        Assert.True(File.Exists(path));

        extracted.Dispose();
        extracted.Dispose(); // 2回目も例外にしない

        Assert.False(File.Exists(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Extracts_from_non_seekable_stream()
    {
        var bytes = File.ReadAllBytes(ExportValid());
        using var stream = new NonSeekableStream(new MemoryStream(bytes));

        using var extracted = BackupReader.Extract(stream, WorkDir);

        Assert.Equal(1, extracted.Manifest.FormatVersion);
        Assert.True(File.Exists(extracted.DatabasePath));
    }

    [Fact]
    public void Accepts_entries_in_either_order()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var zipPath = MakeZip(("undeta.db3", db), ("manifest.json", Utf8(ManifestJson(db))));

        using var extracted = BackupReader.Extract(zipPath, WorkDir);
        Assert.Equal(db, File.ReadAllBytes(extracted.DatabasePath));
    }

    [Fact]
    public void Ignores_unknown_top_level_manifest_keys()
    {
        var zipPath = MakeZipWithManifest(db => "{\"note\":{\"x\":[1]}," + ManifestJson(db)[1..]);
        using var extracted = BackupReader.Extract(zipPath, WorkDir);
        Assert.Equal(1, extracted.Manifest.FormatVersion);
    }

    [Fact]
    public void Creates_work_directory_if_missing()
    {
        var zipPath = ExportValid();
        var work = _dir.File("nested/work");

        using var extracted = BackupReader.Extract(zipPath, work);
        Assert.True(File.Exists(extracted.DatabasePath));
    }

    // ---- ファイルサイズ（20MB） ----

    [Fact]
    public void Size_limits_match_spec()
    {
        Assert.Equal(20L * 1024 * 1024, BackupReader.MaxArchiveBytes);
        Assert.Equal(64L * 1024, BackupReader.MaxManifestBytes);
        Assert.Equal(50L * 1024 * 1024, BackupReader.MaxDatabaseBytes);
    }

    [Fact]
    public void Rejects_file_larger_than_20MB()
    {
        var path = _dir.File("huge.zip");
        using (var fs = new FileStream(path, FileMode.CreateNew))
        {
            fs.SetLength(BackupReader.MaxArchiveBytes + 1);
        }

        Assert.Equal(BackupError.FileTooLarge, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_stream_larger_than_20MB_without_relying_on_length()
    {
        using var stream = new NonSeekableStream(new MemoryStream(new byte[BackupReader.MaxArchiveBytes + 1]));

        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Extract(stream, WorkDir));
        Assert.Equal(BackupError.FileTooLarge, ex.Error);
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_missing_file_as_unreadable()
    {
        Assert.Equal(BackupError.NotZip, ReadError(_dir.File("missing.zip")));
    }

    // ---- 壊れた ZIP ----

    [Fact]
    public void Rejects_non_zip_bytes()
    {
        var path = _dir.File("text.zip");
        File.WriteAllText(path, "this is not a zip");
        Assert.Equal(BackupError.NotZip, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_empty_file()
    {
        var path = _dir.File("empty.zip");
        File.WriteAllBytes(path, []);
        Assert.Equal(BackupError.NotZip, ReadError(path));
    }

    [Fact]
    public void Rejects_truncated_zip()
    {
        var bytes = File.ReadAllBytes(ExportValid());
        var path = _dir.File("truncated.zip");
        File.WriteAllBytes(path, bytes[..(bytes.Length / 2)]);
        Assert.Equal(BackupError.NotZip, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_zip_with_corrupted_entry_data()
    {
        // 圧縮されにくい DB エントリのデータの途中を壊す（展開の失敗か、SHA-256 の照合で必ず止まる）
        var db = RandomNumberGenerator.GetBytes(64 * 1024);
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        var bytes = File.ReadAllBytes(path);
        var dbData = FindLocalEntryDataOffset(bytes, "undeta.db3");
        for (var i = 0; i < 64; i++)
        {
            bytes[dbData + 1000 + i] ^= 0xFF;
        }
        File.WriteAllBytes(path, bytes);

        var error = ReadError(path);
        Assert.True(error is BackupError.NotZip or BackupError.ChecksumMismatch, error.ToString());
        AssertNoFilesLeft();
    }

    // ---- エントリ ----

    [Fact]
    public void Rejects_extra_entry()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db), ("readme.txt", Utf8("hi")));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_missing_database_entry()
    {
        var path = MakeZip(("manifest.json", Utf8(ManifestJson([1, 2, 3]))));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    [Fact]
    public void Rejects_missing_manifest_entry()
    {
        var path = MakeZip(("undeta.db3", Utf8("db")));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    [Fact]
    public void Rejects_empty_zip()
    {
        var path = MakeZip();
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    [Fact]
    public void Rejects_duplicate_entries()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db), ("undeta.db3", db));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    [Fact]
    public void Rejects_directory_entry()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("data/", []), ("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    [Theory]
    [InlineData("../undeta.db3")]
    [InlineData("..\\undeta.db3")]
    [InlineData("data/undeta.db3")]
    [InlineData("data\\undeta.db3")]
    [InlineData("/undeta.db3")]
    [InlineData("./undeta.db3")]
    [InlineData("C:\\undeta.db3")]
    [InlineData("Undeta.db3")]
    [InlineData("undeta.db3 ")]
    [InlineData("..")]
    public void Rejects_database_entry_with_unexpected_name(string name)
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), (name, db));

        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
        AssertNoFilesLeft();
        Assert.False(File.Exists(_dir.File("undeta.db3")));
    }

    [Theory]
    [InlineData("../manifest.json")]
    [InlineData("sub/manifest.json")]
    [InlineData("MANIFEST.JSON")]
    public void Rejects_manifest_entry_with_unexpected_name(string name)
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip((name, Utf8(ManifestJson(db))), ("undeta.db3", db));
        Assert.Equal(BackupError.UnexpectedEntries, ReadError(path));
    }

    // ---- ZIP 爆弾（展開サイズ） ----

    [Fact]
    public void Rejects_database_entry_larger_than_50MB_when_expanded()
    {
        var db = new byte[BackupReader.MaxDatabaseBytes + 1]; // ゼロ埋めはよく縮む
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        Assert.True(new FileInfo(path).Length < BackupReader.MaxArchiveBytes);

        Assert.Equal(BackupError.EntryTooLarge, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Accepts_database_entry_of_exactly_50MB()
    {
        var db = new byte[BackupReader.MaxDatabaseBytes];
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));

        using var extracted = BackupReader.Extract(path, WorkDir);
        Assert.Equal(BackupReader.MaxDatabaseBytes, new FileInfo(extracted.DatabasePath).Length);
    }

    [Fact]
    public void Rejects_manifest_entry_larger_than_64KB_when_expanded()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var json = ManifestJson(db);
        var padded = json + new string(' ', (int)BackupReader.MaxManifestBytes + 1 - json.Length);
        var path = MakeZip(("manifest.json", Utf8(padded)), ("undeta.db3", db));

        Assert.Equal(BackupError.EntryTooLarge, ReadError(path));
    }

    [Fact]
    public void Accepts_manifest_entry_of_exactly_64KB()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var json = ManifestJson(db);
        var padded = json + new string(' ', (int)BackupReader.MaxManifestBytes - json.Length);
        var path = MakeZip(("manifest.json", Utf8(padded)), ("undeta.db3", db));

        using var extracted = BackupReader.Extract(path, WorkDir);
        Assert.Equal(1, extracted.Manifest.FormatVersion);
    }

    [Fact]
    public void Does_not_trust_declared_uncompressed_size()
    {
        // 宣言サイズを小さく偽った 50MB 超のエントリ。宣言どおりに読んで通してしまわないこと
        // （展開の打ち切り・ZIP の不整合・SHA-256 の照合のどれかで止まり、一時ファイルを残さない）
        var db = new byte[BackupReader.MaxDatabaseBytes + 1024];
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        var bytes = File.ReadAllBytes(path);
        PatchDeclaredUncompressedSize(bytes, "undeta.db3", 1024);
        File.WriteAllBytes(path, bytes);

        var error = ReadError(path);
        Assert.True(
            error is BackupError.EntryTooLarge or BackupError.NotZip or BackupError.ChecksumMismatch,
            error.ToString());
        AssertNoFilesLeft();
    }

    // ---- manifest ----

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"format\":\"un-deta-backup\"}")]
    [InlineData("{\"format\":\"un-deta-backup\",\"formatVersion\":1}")]
    public void Rejects_malformed_manifest(string json)
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(json)), ("undeta.db3", db));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_manifest_with_invalid_utf8()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var bytes = Utf8(ManifestJson(db));
        bytes[30] = 0xFF;
        var path = MakeZip(("manifest.json", bytes), ("undeta.db3", db));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Theory]
    [InlineData("other-app")]
    [InlineData("UN-DETA-BACKUP")]
    [InlineData("")]
    public void Rejects_unknown_format(string format)
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, format: format));
        Assert.Equal(BackupError.UnknownFormat, ReadError(path));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("99")]
    public void Rejects_newer_format_version_with_update_hint(string version)
    {
        // 未知の版は構造も違うかもしれないので、ほかの欄より先に判定する
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var json = "{\"format\":\"un-deta-backup\",\"formatVersion\":" + version + ",\"somethingNew\":true}";
        var path = MakeZip(("manifest.json", Utf8(json)), ("undeta.db3", db));
        Assert.Equal(BackupError.NewerFormatVersion, ReadError(path));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"1\"")]
    [InlineData("null")]
    [InlineData("1e400")]
    public void Rejects_invalid_format_version(string version)
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, formatVersion: version));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Theory]
    [InlineData("\"schemaVersion\":1", "\"schemaVersion\":\"1\"")]
    [InlineData("\"schemaVersion\":1", "\"schemaVersion\":0")]
    [InlineData("\"recordCount\":0", "\"recordCount\":-1")]
    [InlineData("\"recordCount\":0", "\"recordCount\":1.5")]
    [InlineData("\"createdAt\":\"2026-11-27T00:30:15.123Z\"", "\"createdAt\":5")]
    [InlineData("\"appVersion\":\"1.0\"", "\"appVersion\":null")]
    [InlineData("\"files\":{", "\"files\":{\"other.bin\":{\"sha256\":\"" + ValidSha + "\",\"size\":1},")]
    public void Rejects_manifest_with_invalid_field(string from, string to)
    {
        var path = MakeZipWithManifest(db =>
        {
            var json = ManifestJson(db);
            Assert.Contains(from, json, StringComparison.Ordinal);
            return json.Replace(from, to, StringComparison.Ordinal);
        });
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Fact]
    public void Rejects_manifest_without_database_file_entry()
    {
        var path = MakeZipWithManifest(db =>
            "{\"format\":\"un-deta-backup\",\"formatVersion\":1,\"schemaVersion\":1,\"createdAt\":\"x\",\"appVersion\":\"1.0\",\"recordCount\":0,\"files\":{}}");
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Theory]
    [InlineData("ABCDEF0000000000000000000000000000000000000000000000000000000000")] // 大文字
    [InlineData("00")] // 短い
    [InlineData("zz00000000000000000000000000000000000000000000000000000000000000")] // 16進でない
    public void Rejects_manifest_with_malformed_sha256(string sha)
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, sha: sha));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Fact]
    public void Rejects_manifest_with_negative_size()
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, size: -1));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    [Fact]
    public void Rejects_manifest_with_duplicate_keys()
    {
        var path = MakeZipWithManifest(db =>
            ManifestJson(db).Replace("\"formatVersion\":1,", "\"formatVersion\":1,\"formatVersion\":1,", StringComparison.Ordinal));
        Assert.Equal(BackupError.InvalidManifest, ReadError(path));
    }

    // ---- ハッシュ・サイズ ----

    [Fact]
    public void Rejects_sha256_mismatch()
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, sha: ValidSha));
        Assert.Equal(BackupError.ChecksumMismatch, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_size_mismatch()
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, size: db.LongLength + 1));
        Assert.Equal(BackupError.ChecksumMismatch, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_database_modified_after_export()
    {
        var zipPath = ExportValid(r => r.Set(D("2026-11-01"), RecordStatus.Done));
        var manifest = ReadEntry(zipPath, "manifest.json");
        var db = ReadEntry(zipPath, "undeta.db3");
        db[^1] ^= 0x01;
        var path = MakeZip(("manifest.json", manifest), ("undeta.db3", db));

        Assert.Equal(BackupError.ChecksumMismatch, ReadError(path));
    }

    // ---- 展開できない・読めないエントリ（セキュリティの見直し） ----

    [Theory]
    [InlineData((ushort)14)] // LZMA（.NET では展開できない）
    [InlineData((ushort)12)] // BZIP2
    [InlineData((ushort)99)] // AES 暗号化（WinZip）
    public void Rejects_entry_with_unsupported_compression_method(ushort method)
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        var bytes = File.ReadAllBytes(path);
        PatchHeaderField(bytes, "undeta.db3", localOffset: 8, centralOffset: 10, value: method);
        File.WriteAllBytes(path, bytes);

        Assert.Equal(BackupError.NotZip, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Rejects_encrypted_entry()
    {
        // 汎用ビットフラグの bit 0（暗号化）。.NET は復号できないので、読めない ZIP として止める
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));
        var bytes = File.ReadAllBytes(path);
        PatchHeaderField(bytes, "undeta.db3", localOffset: 6, centralOffset: 8, value: 0x0001);
        File.WriteAllBytes(path, bytes);

        Assert.Equal(BackupError.NotZip, ReadError(path));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Wal_mode_database_leaves_no_wal_or_shm_files()
    {
        // 書き出しの DB は rollback journal だが、細工された ZIP の DB は WAL のヘッダーかもしれない。
        // 読み取り専用で開いても -wal / -shm を作業ディレクトリに残さない（読めても読めなくてもよい）
        var repo = CreateRepo("wal/undeta.db3");
        var walPath = _dir.File("wal/undeta.db3");
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + walPath + ";Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode = WAL";
            Assert.Equal("wal", cmd.ExecuteScalar());
        }
        _ = repo;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var db = File.ReadAllBytes(walPath);
        Assert.Equal(2, db[18]); // WAL のヘッダー
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("undeta.db3", db));

        try
        {
            var contents = BackupReader.Load(path, WorkDir);
            Assert.Equal(0, contents.Count);
        }
        catch (BackupValidationException)
        {
        }

        AssertNoFilesLeft();
    }

    // ---- 既存データ・後始末 ----

    [Fact]
    public void Failed_validation_does_not_change_existing_data_or_leave_files()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-10-01T00:00:00.000Z");
        var before = repo.GetAll();

        var path = MakeZipWithManifest(db => ManifestJson(db, sha: ValidSha));
        Assert.Throws<BackupValidationException>(() => BackupReader.Extract(path, WorkDir));

        Assert.Equal(before, repo.GetAll());
        Assert.Equal("2026-10-01T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
        AssertNoFilesLeft();
    }

    [Fact]
    public void Successful_extract_does_not_change_existing_data()
    {
        var repo = CreateRepo();
        repo.Set(D("2026-11-01"), RecordStatus.Done);
        var before = repo.GetAll();

        using (BackupReader.Extract(ExportValid(r => r.Set(D("2025-01-01"), RecordStatus.Little)), WorkDir))
        {
        }

        Assert.Equal(before, repo.GetAll());
    }

    [Fact]
    public void Does_not_touch_other_files_in_work_directory()
    {
        var other = Path.Combine(WorkDir, "keep.txt");
        File.WriteAllText(other, "keep");

        var path = MakeZipWithManifest(db => ManifestJson(db, sha: ValidSha));
        Assert.Throws<BackupValidationException>(() => BackupReader.Extract(path, WorkDir));

        Assert.Equal(["keep.txt"], Directory.EnumerateFiles(WorkDir).Select(Path.GetFileName).ToArray());
    }

    [Fact]
    public void Error_message_does_not_contain_entry_names_or_values()
    {
        var db = ReadEntry(ExportValid(), "undeta.db3");
        var path = MakeZip(("manifest.json", Utf8(ManifestJson(db))), ("../2026-11-01.db3", db));

        var ex = Assert.Throws<BackupValidationException>(() => BackupReader.Extract(path, WorkDir));
        Assert.DoesNotContain("2026-11-01", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("..", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Does_not_lock_zip_file_after_failure()
    {
        var path = MakeZipWithManifest(db => ManifestJson(db, sha: ValidSha));
        Assert.Throws<BackupValidationException>(() => BackupReader.Extract(path, WorkDir));

        File.Delete(path);
        Assert.False(File.Exists(path));
    }

    // ---- ZIP の加工（テスト用） ----

    private static int FindLocalEntryDataOffset(byte[] zip, string name)
    {
        var nameBytes = Encoding.UTF8.GetBytes(name);
        for (var i = 0; i + 30 < zip.Length; i++)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(i)) != 0x04034b50)
            {
                continue;
            }
            int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 26));
            int extraLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 28));
            if (zip.AsSpan(i + 30, nameLen).SequenceEqual(nameBytes))
            {
                return i + 30 + nameLen + extraLen;
            }
        }
        throw new Xunit.Sdk.XunitException("local header not found");
    }

    /// <summary>ローカルヘッダーとセントラルディレクトリの 2 バイトの欄（フラグ・圧縮方式など）を書き換える。</summary>
    private static void PatchHeaderField(byte[] zip, string name, int localOffset, int centralOffset, ushort value)
    {
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var patched = 0;
        for (var i = 0; i + 46 < zip.Length; i++)
        {
            var sig = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(i));
            if (sig == 0x04034b50)
            {
                int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 26));
                if (zip.AsSpan(i + 30, nameLen).SequenceEqual(nameBytes))
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(zip.AsSpan(i + localOffset), value);
                    patched++;
                }
            }
            else if (sig == 0x02014b50)
            {
                int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 28));
                if (zip.AsSpan(i + 46, nameLen).SequenceEqual(nameBytes))
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(zip.AsSpan(i + centralOffset), value);
                    patched++;
                }
            }
        }
        Assert.Equal(2, patched);
    }

    /// <summary>ローカルヘッダーとセントラルディレクトリの「展開後のサイズ」を書き換える。</summary>
    private static void PatchDeclaredUncompressedSize(byte[] zip, string name, uint size)
    {
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var patched = 0;
        for (var i = 0; i + 46 < zip.Length; i++)
        {
            var sig = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(i));
            if (sig == 0x04034b50)
            {
                int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 26));
                if (zip.AsSpan(i + 30, nameLen).SequenceEqual(nameBytes))
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(zip.AsSpan(i + 22), size);
                    patched++;
                }
            }
            else if (sig == 0x02014b50)
            {
                int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(i + 28));
                if (zip.AsSpan(i + 46, nameLen).SequenceEqual(nameBytes))
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(zip.AsSpan(i + 24), size);
                    patched++;
                }
            }
        }
        Assert.Equal(2, patched);
    }

    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
