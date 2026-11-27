using System.Globalization;

namespace UnDeta.Core.Backup;

/// <summary>バックアップ ZIP の形式（SPEC「バックアップ」）。</summary>
public static class BackupFormat
{
    /// <summary>manifest.json の <c>format</c>。</summary>
    public const string Format = "un-deta-backup";

    /// <summary>manifest.json の <c>formatVersion</c>（このアプリが書き出す版）。</summary>
    public const int FormatVersion = 1;

    /// <summary>ZIP 内の manifest のエントリ名。</summary>
    public const string ManifestEntryName = "manifest.json";

    /// <summary>ZIP 内の DB スナップショットのエントリ名。</summary>
    public const string DatabaseEntryName = "undeta.db3";

    /// <summary>書き出すファイル名の接頭辞。</summary>
    public const string FileNamePrefix = "undeta-backup-";

    /// <summary>書き出すファイル名の拡張子。</summary>
    public const string FileNameExtension = ".zip";

    /// <summary>共有シートに渡す MIME タイプ。</summary>
    public const string ContentType = "application/zip";

    /// <summary>
    /// <c>undeta-backup-YYYYMMDD-HHmmss.zip</c>。<paramref name="now"/> のオフセットのまま（ローカル時刻）で、UTC に変換しない。
    /// </summary>
    public static string FileNameFor(DateTimeOffset now) =>
        FileNamePrefix + now.DateTime.ToString("yyyyMMdd'-'HHmmss", CultureInfo.InvariantCulture) + FileNameExtension;
}
