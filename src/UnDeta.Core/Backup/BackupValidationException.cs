namespace UnDeta.Core.Backup;

/// <summary>
/// バックアップの検証に失敗した。メッセージにはエントリ名・記録データなどの入力の値を含めない。
/// 画面には <see cref="Error"/> から文言を選んで出す。
/// </summary>
public sealed class BackupValidationException : Exception
{
    public BackupValidationException(BackupError error)
        : base(MessageFor(error))
    {
        Error = error;
    }

    public BackupValidationException(BackupError error, Exception innerException)
        : base(MessageFor(error), innerException)
    {
        Error = error;
    }

    public BackupError Error { get; }

    private static string MessageFor(BackupError error) => error switch
    {
        BackupError.FileTooLarge => "バックアップのファイルが大きすぎます。",
        BackupError.NotZip => "バックアップのファイルを読めませんでした。",
        BackupError.UnexpectedEntries => "バックアップのファイルの中身が想定と違います。",
        BackupError.EntryTooLarge => "バックアップの中身が大きすぎます。",
        BackupError.InvalidManifest => "バックアップの情報（manifest.json）が正しくありません。",
        BackupError.UnknownFormat => "このアプリのバックアップではありません。",
        BackupError.NewerFormatVersion => "新しいバージョンのアプリで作られたバックアップです。アプリを最新にしてください。",
        BackupError.ChecksumMismatch => "バックアップのデータが壊れています。",
        BackupError.CorruptDatabase => "バックアップのデータベースが壊れています。",
        BackupError.NewerSchemaVersion => "新しいバージョンのアプリで作られたデータです。アプリを最新にしてください。",
        BackupError.InvalidSchema => "バックアップのデータベースの形式が想定と違います。",
        BackupError.ManifestMismatch => "バックアップの情報（manifest.json）とデータが一致しません。",
        BackupError.InvalidRecords => "バックアップに正しくない記録が含まれています。",
        _ => "バックアップを読み込めませんでした。",
    };
}
