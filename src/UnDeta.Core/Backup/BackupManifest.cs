using System.Text.Json;
using System.Text.RegularExpressions;

namespace UnDeta.Core.Backup;

/// <summary>manifest.json の <c>files</c> の1件（SHA-256 は16進小文字、サイズはバイト数）。</summary>
public sealed record BackupFileEntry(string Sha256, long Size);

/// <summary>
/// バックアップ ZIP の manifest.json（SPEC「バックアップ」）。
/// <c>files</c> は <see cref="BackupFormat.DatabaseEntryName"/> の1件だけなので <see cref="Database"/> で持つ。
/// </summary>
public sealed partial record BackupManifest(
    string Format,
    int FormatVersion,
    int SchemaVersion,
    string CreatedAt,
    string AppVersion,
    int RecordCount,
    BackupFileEntry Database)
{
    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        AllowDuplicateProperties = false,
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 8,
    };

    /// <summary>
    /// manifest.json（UTF-8）を読む。<c>format</c> → <c>formatVersion</c> の順に先に判定し
    /// （未知の版は構造が違うかもしれないため、ほかの欄より先に「アプリを最新に」とする）、残りの欄の型と値を検証する。
    /// 知らない最上位のキーは無視する。<c>files</c> は <see cref="BackupFormat.DatabaseEntryName"/> の1件だけ。
    /// 問題があれば <see cref="BackupValidationException"/>。
    /// </summary>
    public static BackupManifest Parse(ReadOnlySpan<byte> utf8Json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(utf8Json.ToArray(), ParseOptions);
        }
        catch (JsonException ex)
        {
            throw new BackupValidationException(BackupError.InvalidManifest, ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid();
            }

            if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String)
            {
                throw Invalid();
            }
            if (!string.Equals(format.GetString(), BackupFormat.Format, StringComparison.Ordinal))
            {
                throw new BackupValidationException(BackupError.UnknownFormat);
            }

            if (!root.TryGetProperty("formatVersion", out var versionElement)
                || versionElement.ValueKind != JsonValueKind.Number
                || !versionElement.TryGetInt32(out var formatVersion))
            {
                throw Invalid();
            }
            if (formatVersion > BackupFormat.FormatVersion)
            {
                throw new BackupValidationException(BackupError.NewerFormatVersion);
            }
            if (formatVersion != BackupFormat.FormatVersion)
            {
                throw Invalid();
            }

            var schemaVersion = RequiredInt32(root, "schemaVersion", min: 1);
            var createdAt = RequiredString(root, "createdAt");
            var appVersion = RequiredString(root, "appVersion");
            var recordCount = RequiredInt32(root, "recordCount", min: 0);

            if (!root.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
            {
                throw Invalid();
            }
            BackupFileEntry? database = null;
            foreach (var file in files.EnumerateObject())
            {
                if (database is not null
                    || !string.Equals(file.Name, BackupFormat.DatabaseEntryName, StringComparison.Ordinal)
                    || file.Value.ValueKind != JsonValueKind.Object)
                {
                    throw Invalid();
                }

                var sha256 = RequiredString(file.Value, "sha256");
                if (!Sha256Pattern().IsMatch(sha256))
                {
                    throw Invalid();
                }
                if (!file.Value.TryGetProperty("size", out var sizeElement)
                    || sizeElement.ValueKind != JsonValueKind.Number
                    || !sizeElement.TryGetInt64(out var size)
                    || size < 0)
                {
                    throw Invalid();
                }
                database = new BackupFileEntry(sha256, size);
            }

            return new BackupManifest(
                BackupFormat.Format, formatVersion, schemaVersion, createdAt, appVersion, recordCount,
                database ?? throw Invalid());
        }
    }

    private static BackupValidationException Invalid() => new(BackupError.InvalidManifest);

    private static int RequiredInt32(JsonElement obj, string name, int min) =>
        obj.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out var value)
            && value >= min
            ? value
            : throw Invalid();

    private static string RequiredString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()!
            : throw Invalid();

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();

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
