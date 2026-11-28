namespace UnDeta.Core.Services;

/// <summary>
/// OS のダイアログ（お知らせ・確認・選択肢）。文言は呼び出し側が resx から渡す。
/// App 側の実装は MAUI の <c>DisplayAlert</c> / <c>DisplayActionSheet</c> などで行う。
/// </summary>
public interface IDialogService
{
    /// <summary>お知らせを出し、閉じられるまで待つ。</summary>
    Task AlertAsync(string title, string message, string ok);

    /// <summary>確認を出す。<paramref name="accept"/> が選ばれたら true、<paramref name="cancel"/> や閉じた場合は false。</summary>
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);

    /// <summary>
    /// 選択肢を出す（例: バックアップの復元で「上書きする／統合する」）。カレンダーの日付の記録は <see cref="IDaySheetService"/> の記録シートで行う。
    /// 選ばれた <paramref name="options"/> の添字を返し、キャンセル・閉じた場合は null。
    /// <paramref name="destructiveIndex"/> の選択肢は破壊的な操作として目立たせる（「記録を消す」など）。
    /// 同じ文言の選択肢があっても添字で区別できるよう、文字列ではなく添字を返す。
    /// </summary>
    Task<int?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, int? destructiveIndex = null);
}
