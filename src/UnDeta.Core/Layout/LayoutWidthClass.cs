namespace UnDeta.Core.Layout;

/// <summary>ウィンドウ幅による3段階の区分（SPEC「折りたたみ端末・大画面・回転」）。</summary>
public enum LayoutWidthClass
{
    /// <summary>幅 &lt; 600: 1列で幅いっぱい。</summary>
    Compact = 0,

    /// <summary>600 ≤ 幅 &lt; 840: 1列のまま、内容の最大幅を決めて中央寄せ。</summary>
    Medium = 1,

    /// <summary>幅 ≥ 840: 同じ幅の2列（左: 今日・ボタン・N日、右: カレンダー・ヒートマップ）。</summary>
    Expanded = 2,
}
