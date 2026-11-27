namespace UnDeta.Core.ViewModels;

/// <summary>
/// バックアップ画面のダイアログ・共有シートの文言（SPEC「バックアップ」）。
/// 文言は App 側が resx から渡す（Core の ViewModel は表示文字列を直書きしない）。
/// 復元・PWA 文字列の読み込みの文言は後続のタスクで足す（必須プロパティを増やす）。
/// </summary>
public sealed record BackupTexts
{
    /// <summary>共有シートの見出し。</summary>
    public required string ShareTitle { get; init; }

    /// <summary>エラーのダイアログの見出し。</summary>
    public required string ErrorTitle { get; init; }

    /// <summary>バックアップの作成に失敗したとき（記録・最後のバックアップ日時は変わっていない）。</summary>
    public required string ExportFailed { get; init; }

    /// <summary>共有シートで渡せなかったとき（バックアップしたことにしない）。</summary>
    public required string ShareFailed { get; init; }

    /// <summary>ダイアログを閉じるボタン。</summary>
    public required string Ok { get; init; }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrEmpty(ShareTitle);
        ArgumentException.ThrowIfNullOrEmpty(ErrorTitle);
        ArgumentException.ThrowIfNullOrEmpty(ExportFailed);
        ArgumentException.ThrowIfNullOrEmpty(ShareFailed);
        ArgumentException.ThrowIfNullOrEmpty(Ok);
    }
}
