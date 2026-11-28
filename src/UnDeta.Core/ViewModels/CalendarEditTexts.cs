namespace UnDeta.Core.ViewModels;

/// <summary>
/// カレンダーの日付をタップしたときの記録シートの文言（SPEC「機能」4: 見出しはその日の日付、出た／ちょっと出た／記録を消す／キャンセル、
/// キャラクターを押したときのホームと同じ演出の文字）。文言は App 側が resx から渡す（Core の ViewModel は表示文字列を直書きしない）。
/// </summary>
/// <param name="Title">シートの見出し（その日の日付から作る）。</param>
/// <param name="Done">「出た」。</param>
/// <param name="Little">「ちょっと出た」。</param>
/// <param name="Clear">「記録を消す」。</param>
/// <param name="Cancel">「キャンセル」。</param>
/// <param name="CelebrationDone">「出た」を押したときの演出の文字（ホームと同じ「すっきり！」）。</param>
/// <param name="CelebrationLittle">「ちょっと出た」を押したときの演出の文字（ホームと同じ「ちょっとすっきり」）。</param>
/// <param name="Recorded">記録済みのボタンの読み上げ（ボタンの文字から「出た（記録済み）」を作る）。</param>
public sealed record CalendarEditTexts(
    Func<DateOnly, string> Title,
    string Done,
    string Little,
    string Clear,
    string Cancel,
    string CelebrationDone,
    string CelebrationLittle,
    Func<string, string> Recorded);
