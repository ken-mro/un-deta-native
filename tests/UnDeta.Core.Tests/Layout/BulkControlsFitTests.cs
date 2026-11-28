using UnDeta.Core.Layout;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 「まとめて記録」の「出た」「ちょっと出た」「完了」の並べ方。3つを1行に並べると種類のボタンの文字が折り返す幅
/// （2列の Fold 相当でカードが狭いとき・文字を大きくしたとき）では、「完了」を2行目に回して種類のボタンを1行で読めるようにする。
/// 種類のボタンは同じ幅（*,*）なので、広い方の文字に合わせて判定する。
/// </summary>
public sealed class BulkControlsFitTests
{
    [Fact]
    public void Fits_in_one_row_when_both_kind_buttons_get_their_width()
    {
        // 幅 340（スマホのカード）: (340 - 8*2 - 64) / 2 = 130 ≥ 112
        Assert.False(BulkControlsFit.FinishOnSecondRow(340, kindWidth: 112, finishWidth: 64, spacing: 8));
    }

    [Fact]
    public void Moves_finish_to_second_row_when_kind_buttons_would_wrap()
    {
        // 幅 270（2列の Fold 相当のカード）: (270 - 16 - 64) / 2 = 95 < 112
        Assert.True(BulkControlsFit.FinishOnSecondRow(270, kindWidth: 112, finishWidth: 64, spacing: 8));
    }

    [Fact]
    public void Exact_fit_stays_in_one_row()
    {
        Assert.False(BulkControlsFit.FinishOnSecondRow(2 * 100 + 64 + 16, kindWidth: 100, finishWidth: 64, spacing: 8));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void Unknown_width_keeps_one_row(double width)
    {
        // 測る前（幅 0 など）は今までどおり1行
        Assert.False(BulkControlsFit.FinishOnSecondRow(width, kindWidth: 112, finishWidth: 64, spacing: 8));
    }
}
