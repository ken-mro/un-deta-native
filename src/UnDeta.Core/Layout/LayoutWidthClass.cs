namespace UnDeta.Core.Layout;

/// <summary>ウィンドウ幅による3段階の区分（SPEC「折りたたみ端末・大画面・回転」）。</summary>
public enum LayoutWidthClass
{
    /// <summary>幅 &lt; 600: 1列で幅いっぱい。</summary>
    Compact = 0,

    /// <summary>600 ≤ 幅 &lt; 840: 同じ幅の2列（開いた Galaxy Z Fold・Pixel Fold・iPhone Duo の内画面など）。</summary>
    Medium = 1,

    /// <summary>幅 ≥ 840: 同じ幅の2列（左: 今日・ボタン・N日・導線、右: タブでカレンダー／これまでの記録）。</summary>
    Expanded = 2,
}
