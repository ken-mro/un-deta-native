namespace UnDeta.Core.Theme;

/// <summary>
/// アプリの配色。PWA 版 reference/pwa/styles.css の CSS 変数（:root と prefers-color-scheme: dark）と同じ値。
/// App の Resources/Styles/Colors.xaml はこの表と一致させる（テストで固定）。
/// </summary>
public static class AppPalette
{
    /// <summary>画面の背景（--bg）。</summary>
    public static readonly ThemeColor Bg = new(nameof(Bg), "#FBF8F3", "#1B1714");

    /// <summary>カードなどの面（--surface）。</summary>
    public static readonly ThemeColor Surface = new(nameof(Surface), "#FFFFFF", "#2A231D");

    /// <summary>本文の文字（--text）。</summary>
    public static readonly ThemeColor Text = new(nameof(Text), "#2B2420", "#F2EBE3");

    /// <summary>補足の文字（--text-muted）。</summary>
    public static readonly ThemeColor TextMuted = new(nameof(TextMuted), "#5F554D", "#C4B8AA");

    /// <summary>強調色・「出た」の塗り（--accent）。</summary>
    public static readonly ThemeColor Accent = new(nameof(Accent), "#9A5B1E", "#D99455");

    /// <summary>強調色の上の文字（--accent-text）。</summary>
    public static readonly ThemeColor AccentText = new(nameof(AccentText), "#FFFFFF", "#1B1714");

    /// <summary>控えめなボタンの背景（--secondary）。</summary>
    public static readonly ThemeColor Secondary = new(nameof(Secondary), "#ECE5DA", "#3A3029");

    /// <summary>控えめなボタンの文字（--secondary-text）。</summary>
    public static readonly ThemeColor SecondaryText = new(nameof(SecondaryText), "#3D342D", "#F2EBE3");

    /// <summary>フォーカスの枠（--focus）。</summary>
    public static readonly ThemeColor Focus = new(nameof(Focus), "#1F6FEB", "#7AB0FF");

    /// <summary>破壊的な操作・エラー（--danger）。</summary>
    public static readonly ThemeColor Danger = new(nameof(Danger), "#A3261B", "#FF8F80");

    /// <summary>枠線（--border）。</summary>
    public static readonly ThemeColor Border = new(nameof(Border), "#CFC5B6", "#5C4F44");

    /// <summary>ヒートマップの未記録のマス（--cell-none）。</summary>
    public static readonly ThemeColor CellNone = new(nameof(CellNone), "#E6DFD3", "#3A3029");

    /// <summary>カレンダーの「ちょっと出た」の薄い塗り（--little-bg）。</summary>
    public static readonly ThemeColor LittleBg = new(nameof(LittleBg), "#E9CFAE", "#6A4A2B");

    /// <summary>「ちょっと出た」の塗りの上の文字（--little-text）。</summary>
    public static readonly ThemeColor LittleText = new(nameof(LittleText), "#3D2A14", "#F6E6D2");

    /// <summary>ヒートマップの「ちょっと出た」のマス（--cell-little）。</summary>
    public static readonly ThemeColor CellLittle = new(nameof(CellLittle), "#D8A46A", "#8A5F36");

    /// <summary>お知らせ（催促など）の背景（--warn-bg）。</summary>
    public static readonly ThemeColor WarnBg = new(nameof(WarnBg), "#FFF3D6", "#3A2F12");

    /// <summary>お知らせの文字（--warn-text）。</summary>
    public static readonly ThemeColor WarnText = new(nameof(WarnText), "#4A3500", "#F6E4B4");

    /// <summary>お知らせの枠（--warn-border）。</summary>
    public static readonly ThemeColor WarnBorder = new(nameof(WarnBorder), "#E8C66A", "#8A6D1F");

    /// <summary>すべての色（PWA 版の CSS 変数の順）。</summary>
    public static IReadOnlyList<ThemeColor> All { get; } = Array.AsReadOnly(
    [
        Bg, Surface, Text, TextMuted, Accent, AccentText, Secondary, SecondaryText, Focus, Danger,
        Border, CellNone, LittleBg, LittleText, CellLittle, WarnBg, WarnText, WarnBorder,
    ]);

    /// <summary>
    /// システムバー（ステータスバー・ナビゲーションバー）のアイコンを暗い色にするか。
    /// 画面の背景（Bg）に対して黒と白のうち読みやすい方を選ぶ（ライトなら暗いアイコン、ダークなら明るいアイコン）。
    /// </summary>
    public static bool UseDarkSystemBarIcons(bool isDarkTheme)
    {
        var bg = isDarkTheme ? Bg.Dark : Bg.Light;
        return ColorContrast.Ratio("#000000", bg) > ColorContrast.Ratio("#FFFFFF", bg);
    }
}
