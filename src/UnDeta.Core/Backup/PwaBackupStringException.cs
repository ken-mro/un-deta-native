namespace UnDeta.Core.Backup;

/// <summary>
/// PWA 版のバックアップ文字列を読めなかった。メッセージには入力の文字列・記録データを含めない。
/// 画面には <see cref="Error"/> から文言を選んで出す。
/// </summary>
public sealed class PwaBackupStringException : Exception
{
    public PwaBackupStringException(PwaBackupStringError error)
        : base(MessageFor(error))
    {
        Error = error;
    }

    public PwaBackupStringError Error { get; }

    // 文言は PWA 版（backup-codec.js の MESSAGES）と同じ
    private static string MessageFor(PwaBackupStringError error) => error switch
    {
        PwaBackupStringError.Empty => "バックアップの文字列が入力されていません。",
        PwaBackupStringError.TooLong => "文字列が長すぎます。貼り付けた内容をご確認ください。",
        PwaBackupStringError.Malformed => "バックアップの文字列として読み取れませんでした。コピーした文字列をそのまま貼り付けてください。",
        PwaBackupStringError.UnknownVersion => "このアプリでは読み込めない形式です。アプリを最新にしてからお試しください。",
        PwaBackupStringError.Checksum => "文字列の一部が欠けているか、書き換わっているようです。もう一度コピーし直してください。",
        _ => "バックアップの文字列を読み込めませんでした。",
    };
}
