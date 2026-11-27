using UnDeta.Core.Backup;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// バックアップ画面のダイアログ・共有シート・ファイル選択の文言（SPEC「バックアップ」）。
/// 文言は App 側が resx から渡す（Core の ViewModel は表示文字列を直書きしない）。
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

    /// <summary>復元: ファイル選択の見出し。</summary>
    public required string PickTitle { get; init; }

    /// <summary>復元: 選んだファイルを開けなかった・ファイル選択が使えなかったとき（何も変えていない）。</summary>
    public required string OpenFailed { get; init; }

    /// <summary>復元: 検証に失敗したときの文言を、問題の種類から選ぶ（何も変えていない）。</summary>
    public required Func<BackupError, string> ValidationFailed { get; init; }

    /// <summary>
    /// 復元: 内容の確認（「上書き」「統合」を選ぶダイアログの見出し）を、件数・最初の日付・最後の日付から作る。
    /// 記録が0件なら日付は null。
    /// </summary>
    public required Func<int, DateOnly?, DateOnly?, string> RestoreSummary { get; init; }

    /// <summary>復元: 「上書き」（今の記録を読み込む内容で置き換える）。</summary>
    public required string Overwrite { get; init; }

    /// <summary>復元: 「統合」（両方の記録を合わせる）。</summary>
    public required string Merge { get; init; }

    /// <summary>選択ダイアログのキャンセル。</summary>
    public required string Cancel { get; init; }

    /// <summary>復元（統合）: 同じ日に別の記録がある日数から、どちらを優先するかを聞く見出しを作る。</summary>
    public required Func<int, string> ConflictSummary { get; init; }

    /// <summary>復元（統合）: 読み込む側を優先する。</summary>
    public required string PreferIncoming { get; init; }

    /// <summary>復元（統合）: 今の記録を優先する。</summary>
    public required string PreferCurrent { get; init; }

    /// <summary>復元: 適用前の自動退避に失敗したので復元しなかったとき（記録は変わっていない）。</summary>
    public required string SafetyBackupFailed { get; init; }

    /// <summary>復元: 適用に失敗したとき（記録は元のまま）。</summary>
    public required string RestoreFailed { get; init; }

    /// <summary>復元が終わったときのダイアログの見出し。</summary>
    public required string RestoreCompletedTitle { get; init; }

    /// <summary>復元が終わったときの文言。</summary>
    public required string RestoreCompleted { get; init; }

    /// <summary>
    /// PWA 文字列の読み込み: 文字列を読めなかったときの文言を、問題の種類から選ぶ（何も変えていない）。
    /// 読み込めた後の内容の確認・上書き／統合・衝突の確認・完了の文言は ZIP の復元と共通。
    /// </summary>
    public required Func<PwaBackupStringError, string> PwaStringInvalid { get; init; }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrEmpty(ShareTitle);
        ArgumentException.ThrowIfNullOrEmpty(ErrorTitle);
        ArgumentException.ThrowIfNullOrEmpty(ExportFailed);
        ArgumentException.ThrowIfNullOrEmpty(ShareFailed);
        ArgumentException.ThrowIfNullOrEmpty(Ok);
        ArgumentException.ThrowIfNullOrEmpty(PickTitle);
        ArgumentException.ThrowIfNullOrEmpty(OpenFailed);
        ArgumentNullException.ThrowIfNull(ValidationFailed);
        ArgumentNullException.ThrowIfNull(RestoreSummary);
        ArgumentException.ThrowIfNullOrEmpty(Overwrite);
        ArgumentException.ThrowIfNullOrEmpty(Merge);
        ArgumentException.ThrowIfNullOrEmpty(Cancel);
        ArgumentNullException.ThrowIfNull(ConflictSummary);
        ArgumentException.ThrowIfNullOrEmpty(PreferIncoming);
        ArgumentException.ThrowIfNullOrEmpty(PreferCurrent);
        ArgumentException.ThrowIfNullOrEmpty(SafetyBackupFailed);
        ArgumentException.ThrowIfNullOrEmpty(RestoreFailed);
        ArgumentException.ThrowIfNullOrEmpty(RestoreCompletedTitle);
        ArgumentException.ThrowIfNullOrEmpty(RestoreCompleted);
        ArgumentNullException.ThrowIfNull(PwaStringInvalid);
    }
}
