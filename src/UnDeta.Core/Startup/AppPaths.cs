using UnDeta.Core.Backup;

namespace UnDeta.Core.Startup;

/// <summary>アプリのファイルの置き場所（SPEC「データ」）。</summary>
public static class AppPaths
{
    /// <summary>DB のファイル名。バックアップ ZIP の中の DB と同じ名前。</summary>
    public const string DatabaseFileName = BackupFormat.DatabaseEntryName;

    /// <summary><c>appDataDirectory/undeta.db3</c>（App 側は <c>FileSystem.AppDataDirectory</c> を渡す）。</summary>
    public static string DatabasePath(string appDataDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(appDataDirectory);
        return Path.Combine(appDataDirectory, DatabaseFileName);
    }
}
