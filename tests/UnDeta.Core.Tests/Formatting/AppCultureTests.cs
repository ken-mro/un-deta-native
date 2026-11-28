using System.Globalization;
using UnDeta.Core.Formatting;

namespace UnDeta.Core.Tests.Formatting;

/// <summary>
/// OS の言語設定（Android 13 以降の「アプリごとの言語」を含む）の言語タグから、アプリで使うカルチャを決める
/// （SPEC「多言語」: 端末の言語が日本語なら日本語、それ以外は英語。アプリごとの言語に対応する）。
/// </summary>
public class AppCultureTests
{
    [Theory]
    [InlineData("ja-JP", "ja-JP")]
    [InlineData("ja", "ja")]
    [InlineData("en-US", "en-US")]
    [InlineData("en-GB", "en-GB")]
    [InlineData("fr-FR", "fr-FR")]
    public void FromLanguageTag_uses_the_tag_as_is(string tag, string expected) =>
        Assert.Equal(expected, AppCulture.FromLanguageTag(tag)!.Name);

    [Theory]
    [InlineData("ja-JP-u-fw-sun", "ja")]   // Android の地域設定の拡張（週の始まりなど）が付いたタグ
    [InlineData("ja-JP-u-mu-celsius", "ja")]
    [InlineData("en-US-u-fw-mon", "en")]
    public void FromLanguageTag_falls_back_to_language_when_extensions_are_attached(string tag, string expectedLanguage) =>
        Assert.Equal(expectedLanguage, AppCulture.FromLanguageTag(tag)!.TwoLetterISOLanguageName);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("und")]
    [InlineData("!!")]
    public void FromLanguageTag_returns_null_when_there_is_nothing_usable(string? tag) =>
        Assert.Null(AppCulture.FromLanguageTag(tag));

    [Fact]
    public void Japanese_tag_leads_to_japanese_display()
    {
        var culture = AppCulture.FromLanguageTag("ja-JP-u-fw-sun")!;
        Assert.Equal(DisplayLanguage.Japanese, DisplayFormat.LanguageOf(culture));
    }

    [Fact]
    public void Apply_sets_current_and_default_cultures()
    {
        var saved = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture,
            CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture);
        try
        {
            var ja = CultureInfo.GetCultureInfo("ja-JP");
            AppCulture.Apply(ja);

            Assert.Equal("ja-JP", CultureInfo.CurrentCulture.Name);
            Assert.Equal("ja-JP", CultureInfo.CurrentUICulture.Name);
            Assert.Equal("ja-JP", CultureInfo.DefaultThreadCurrentCulture!.Name);
            Assert.Equal("ja-JP", CultureInfo.DefaultThreadCurrentUICulture!.Name);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved.Item1;
            CultureInfo.CurrentUICulture = saved.Item2;
            CultureInfo.DefaultThreadCurrentCulture = saved.Item3;
            CultureInfo.DefaultThreadCurrentUICulture = saved.Item4;
        }
    }

    [Fact]
    public void Apply_rejects_null() =>
        Assert.Throws<ArgumentNullException>(() => AppCulture.Apply(null!));

    // ---- アプリごとの言語と端末の言語のどちらを使うか ----
    // Android では AppCompat が構成の言語を端末の言語で上書きするので、アプリごとの言語（LocaleManager）を先に見る

    [Theory]
    [InlineData("ja-JP", "en-US", "ja-JP")]   // アプリごとの言語が優先
    [InlineData("en-US", "ja-JP", "en-US")]
    [InlineData(null, "ja-JP", "ja-JP")]      // アプリごとの言語が未設定なら端末の言語
    [InlineData("", "ja-JP", "ja-JP")]
    [InlineData("und", "ja-JP", "ja-JP")]     // 使えないタグは飛ばす
    public void Resolve_prefers_the_per_app_language(string? appTag, string? systemTag, string expected) =>
        Assert.Equal(expected, AppCulture.Resolve(appTag, systemTag)!.Name);

    [Fact]
    public void Resolve_returns_null_when_neither_is_usable() =>
        Assert.Null(AppCulture.Resolve(null, ""));
}
