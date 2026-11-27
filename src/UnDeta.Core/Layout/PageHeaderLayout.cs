namespace UnDeta.Core.Layout;

/// <summary>
/// 規約・ポリシー画面のヘッダー（左に戻るボタンの列、中央に題名、右に同じ幅の空き列）の寸法と題名の文字。
/// 題名は字間を広げず、ホームの見出し（24）より少し小さくして、通常の文字サイズなら幅 360dp の端末でも
/// 日本語の「プライバシーポリシー」（全角10文字）が1行に収まるようにする（以前は字間のせいで「ー」だけ次の行に出た）。
/// 文字サイズを大きくしたときは省略せずに折り返す。
/// </summary>
public static class PageHeaderLayout
{
    /// <summary>画面の左右の余白（dp / pt）。</summary>
    public const double PagePadding = 20;

    /// <summary>戻るボタンの列と、題名を中央に置くための右の空き列の幅。</summary>
    public const double SideColumnWidth = 48;

    /// <summary>列の間のすき間。</summary>
    public const double ColumnSpacing = 8;

    /// <summary>題名の文字の大きさ。</summary>
    public const double TitleFontSize = 20;

    /// <summary>題名の字間（広げない）。</summary>
    public const double TitleCharacterSpacing = 0;

    /// <summary>1行に収まることを保証する最も狭い端末の幅。</summary>
    public const double NarrowestPhoneWidth = 360;

    /// <summary>半角の文字の幅の見積もり（太字の欧文の平均より広め、em）。</summary>
    private const double HalfWidthEm = 0.62;

    /// <summary>ウィンドウの幅から、題名の列に使える幅を求める（Medium 以上は内容の最大幅で頭打ち）。</summary>
    public static double TitleAvailableWidth(double windowWidth)
    {
        var content = Math.Min(Math.Max(windowWidth - PagePadding * 2, 0), AdaptiveLayout.MediumContentMaxWidth);
        return Math.Max(content - SideColumnWidth * 2 - ColumnSpacing * 2, 0);
    }

    /// <summary>題名の幅の見積もり（全角は 1em、それ以外は <see cref="HalfWidthEm"/>、字間を足す）。</summary>
    public static double EstimateTitleWidth(string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        var ems = 0.0;
        var count = 0;
        foreach (var rune in title.EnumerateRunes())
        {
            ems += IsFullWidth(rune.Value) ? 1.0 : HalfWidthEm;
            count++;
        }

        return ems * TitleFontSize + count * TitleCharacterSpacing;
    }

    /// <summary>通常の文字サイズで題名が1行に収まるか。</summary>
    public static bool TitleFitsOnOneLine(string title, double windowWidth) =>
        EstimateTitleWidth(title) <= TitleAvailableWidth(windowWidth);

    private static bool IsFullWidth(int c) =>
        c is >= 0x1100 and <= 0x115F        // ハングル字母
        or >= 0x2E80 and <= 0x303E           // CJK 部首・記号と句読点
        or >= 0x3041 and <= 0x33FF           // ひらがな・カタカナ（長音符 ー を含む）・CJK 互換
        or >= 0x3400 and <= 0x4DBF           // CJK 統合漢字拡張 A
        or >= 0x4E00 and <= 0x9FFF           // CJK 統合漢字
        or >= 0xAC00 and <= 0xD7A3           // ハングル音節
        or >= 0xF900 and <= 0xFAFF           // CJK 互換漢字
        or >= 0xFE30 and <= 0xFE4F           // CJK 互換形
        or >= 0xFF01 and <= 0xFF60           // 全角英数・記号
        or >= 0xFFE0 and <= 0xFFE6
        or >= 0x20000 and <= 0x3FFFD;        // CJK 統合漢字拡張 B 以降
}
