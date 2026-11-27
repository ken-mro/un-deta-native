namespace UnDeta.Core.Backup;

/// <summary>
/// 復元前の自動退避（before-restore.zip）に失敗したため、復元を適用しなかった。記録は変わっていない。
/// メッセージにはパス・記録データを含めない（原因は <see cref="Exception.InnerException"/>）。
/// </summary>
public sealed class SafetyBackupException : Exception
{
    public SafetyBackupException(Exception innerException)
        : base("復元前のデータの退避に失敗したため、復元しませんでした。", innerException)
    {
    }
}
