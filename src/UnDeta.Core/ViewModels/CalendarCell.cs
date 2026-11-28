using UnDeta.Core.Calendar;
using UnDeta.Core.Records;

namespace UnDeta.Core.ViewModels;

/// <summary>カレンダー画面の1マス（その月の1日分）。位置は日曜始まりの行・列。</summary>
/// <param name="Day">その日（記録シートを出すコマンドに渡す）。</param>
/// <param name="Row">行（0 から）。</param>
/// <param name="Column">列（0＝日曜 〜 6＝土曜）。</param>
/// <param name="Text">日の数字。</param>
/// <param name="Description">読み上げ（日付・状態・今日か）。</param>
/// <param name="Hint">読み上げのヒント（「まとめて記録」中だけ、タップで何が起きるか。それ以外は空）。</param>
public sealed record CalendarCell(CalendarDay Day, int Row, int Column, string Text, string Description, string Hint = "")
{
    public RecordStatus Status => Day.Status;

    /// <summary>今日か（強調する）。</summary>
    public bool IsToday => Day.IsToday;

    /// <summary>押せるか（未来の日は押せない）。</summary>
    public bool IsEnabled => !Day.IsFuture;
}
