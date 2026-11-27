using System.Text.Json;

namespace UnDeta.Core.Backup;

/// <summary>manifest.json の <c>files</c> の1件（SHA-256 は16進小文字、サイズはバイト数）。</summary>
public sealed record BackupFileEntry(string Sha256, long Size);

/// <summary>
/// バックアップ ZIP の manifest.json（SPEC「バックアップ」）。
/// <c>files</c> は <see cref="BackupFormat.DatabaseEntryName"/> の1件だけなので <see cref="Database"/> で持つ。
/// </summary>
public sealed record BackupManifest(
    string Format,
    int FormatVersion,
    int SchemaVersion,
    string CreatedAt,
    string AppVersion,
    int RecordCount,
    BackupFileEntry Database)
{
    /// <summary>SPEC の順序のキーで、空白なしの JSON（UTF-8 で書くときは BOM なし）にする。</summary>
    public string ToJson()
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("format", Format);
            writer.WriteNumber("formatVersion", FormatVersion);
            writer.WriteNumber("schemaVersion", SchemaVersion);
            writer.WriteString("createdAt", CreatedAt);
            writer.WriteString("appVersion", AppVersion);
            writer.WriteNumber("recordCount", RecordCount);
            writer.WriteStartObject("files");
            writer.WriteStartObject(BackupFormat.DatabaseEntryName);
            writer.WriteString("sha256", Database.Sha256);
            writer.WriteNumber("size", Database.Size);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}

/// <summary>書き出しの結果。</summary>
public sealed record BackupResult(string FilePath, string FileName, BackupManifest Manifest);
