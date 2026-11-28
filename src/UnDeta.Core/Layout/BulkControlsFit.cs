namespace UnDeta.Core.Layout;

/// <summary>
/// 「まとめて記録」の「出た」「ちょっと出た」「完了」の並べ方の判断。種類のボタンは同じ幅（*,*）で、完了は文字の幅（Auto）。
/// 3つを1行に並べると種類のボタンが文字の幅に届かず折り返す（2列の Fold 相当の狭いカード・大きな文字）なら、
/// 完了を2行目に回す。測り方（実際の文字の幅）は App から渡す。
/// </summary>
public static class BulkControlsFit
{
    /// <summary>
    /// 完了を2行目に回すか。<paramref name="width"/> は並べる幅、<paramref name="kindWidth"/> は種類のボタンの広い方の文字に要る幅、
    /// <paramref name="finishWidth"/> は完了に要る幅、<paramref name="spacing"/> はボタンの間。幅がまだ分からない（0 以下・NaN）なら1行。
    /// </summary>
    public static bool FinishOnSecondRow(double width, double kindWidth, double finishWidth, double spacing)
    {
        if (!(width > 0))
        {
            return false;
        }

        var perKind = (width - finishWidth - (2 * spacing)) / 2;
        return perKind < kindWidth;
    }
}
