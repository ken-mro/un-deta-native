namespace UnDeta.Core.Theme;

/// <summary>ライト／ダークの2つの値を持つ色（#RRGGBB、大文字）。</summary>
/// <param name="Name">名前（PWA 版の CSS 変数名をパスカルケースにしたもの。例: --text-muted → TextMuted）。</param>
/// <param name="Light">ライトテーマの値。</param>
/// <param name="Dark">ダークテーマの値。</param>
public sealed record ThemeColor(string Name, string Light, string Dark)
{
    /// <summary>App の Colors.xaml でライトの値に付けるキー（例: BgLight）。</summary>
    public string LightKey => Name + "Light";

    /// <summary>App の Colors.xaml でダークの値に付けるキー（例: BgDark）。</summary>
    public string DarkKey => Name + "Dark";
}
