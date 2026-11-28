using System.Globalization;

namespace UnDeta.Core.Formatting;

/// <summary>
/// OS の言語設定からアプリで使うカルチャを決めて反映する。
/// Android 13 以降の「アプリごとの言語」は .NET の <see cref="CultureInfo.CurrentUICulture"/> に反映されないため、
/// 起動時に OS の構成の言語タグ（例: "ja-JP"、"ja-JP-u-fw-sun"）からカルチャを作って設定する。
/// </summary>
public static class AppCulture
{
    /// <summary>
    /// BCP 47 の言語タグからカルチャを作る。拡張（-u-… など）付きで作れないときは言語の部分だけで作る。
    /// 使えるものがなければ null（そのときは今のカルチャのままにする）。
    /// </summary>
    public static CultureInfo? FromLanguageTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var trimmed = tag.Trim();
        var language = trimmed.Split('-', '_')[0];
        if (string.Equals(language, "und", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return TryGet(trimmed) ?? TryGet(language);
    }

    /// <summary>
    /// アプリごとの言語（Android 13 以降の LocaleManager）を優先し、未設定・使えないときは端末（構成）の言語にする。
    /// Android では AppCompat が構成の言語を端末の言語で上書きするため、構成だけではアプリごとの言語がわからない。
    /// </summary>
    public static CultureInfo? Resolve(string? perAppLanguageTag, string? systemLanguageTag) =>
        FromLanguageTag(perAppLanguageTag) ?? FromLanguageTag(systemLanguageTag);

    /// <summary>カルチャをアプリ全体（今のスレッドと、これから作られるスレッド）に設定する。</summary>
    public static void Apply(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    private static CultureInfo? TryGet(string name)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(name, predefinedOnly: true);
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
