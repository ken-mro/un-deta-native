namespace UnDeta.Core.ViewModels;

/// <summary>
/// カレンダーの修正ダイアログの文言（SPEC「機能」4: 出た／ちょっと出た／記録を消す／キャンセル）。
/// 文言は App 側が resx から渡す（Core の ViewModel は表示文字列を直書きしない）。
/// </summary>
/// <param name="Title">ダイアログの見出し（修正する日付から作る）。</param>
/// <param name="Done">「出た」。</param>
/// <param name="Little">「ちょっと出た」。</param>
/// <param name="Clear">「記録を消す」（破壊的な選択肢として出す）。</param>
/// <param name="Cancel">「キャンセル」。</param>
public sealed record CalendarEditTexts(
    Func<DateOnly, string> Title,
    string Done,
    string Little,
    string Clear,
    string Cancel);
