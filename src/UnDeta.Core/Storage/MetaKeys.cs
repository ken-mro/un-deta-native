namespace UnDeta.Core.Storage;

/// <summary><c>meta</c> テーブルのキー。</summary>
public static class MetaKeys
{
    /// <summary>最後にバックアップを書き出した日時（ISO 8601 UTC）。</summary>
    public const string LastBackupAt = "last_backup_at";

    /// <summary>バックアップ催促を「あとで」で閉じた日（ローカルの日付キー YYYY-MM-DD）。</summary>
    public const string BackupReminderDismissedOn = "backup_reminder_dismissed_on";
}
