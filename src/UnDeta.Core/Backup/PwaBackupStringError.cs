namespace UnDeta.Core.Backup;

/// <summary>
/// PWA 版のバックアップ文字列を読めなかった理由（画面のエラーメッセージの出し分けに使う）。
/// reference/pwa/src/lib/backup-codec.js の BackupError の code と1対1で対応する。
/// </summary>
public enum PwaBackupStringError
{
    /// <summary>入力がない（空白だけを含む）。JS の <c>EMPTY</c>。</summary>
    Empty,

    /// <summary>長すぎる（空白を除いて 50,000 文字超、または空白込みで 100,000 文字超）。JS の <c>TOO_LONG</c>。</summary>
    TooLong,

    /// <summary>base64url 以外の文字を含む、バイト列として足りない・余る、表せない日付を含む。JS の <c>MALFORMED</c>。</summary>
    Malformed,

    /// <summary>先頭の版が '1' ではない（新しい版などで読めない）。JS の <c>UNKNOWN_VERSION</c>。</summary>
    UnknownVersion,

    /// <summary>CRC-8 が一致しない（一部が欠けた・書き換わった）。JS の <c>CHECKSUM</c>。</summary>
    Checksum,
}
