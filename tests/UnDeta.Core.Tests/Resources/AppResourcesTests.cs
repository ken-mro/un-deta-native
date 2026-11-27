using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnDeta.Core.Resources.Strings;

namespace UnDeta.Core.Tests.Resources;

/// <summary>
/// 表示文字列の resx（英語＝既定、日本語）と、MSBuild で生成する強い型付けクラス AppResources のテスト。
/// </summary>
public sealed partial class AppResourcesTests
{
    private const string EnglishPath = "src/UnDeta.Core/Resources/Strings/AppResources.resx";
    private const string JapanesePath = "src/UnDeta.Core/Resources/Strings/AppResources.ja.resx";

    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static Dictionary<string, string> Load(string relative)
    {
        var doc = XDocument.Load(RepoFiles.PathOf(relative));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var data in doc.Root!.Elements("data"))
        {
            var name = (string)data.Attribute("name")!;
            Assert.False(result.ContainsKey(name), $"キーが重複しています: {name}");
            result[name] = (string?)data.Element("value") ?? "";
        }

        return result;
    }

    private static Dictionary<string, string> EnglishEntries => Load(EnglishPath);

    private static Dictionary<string, string> JapaneseEntries => Load(JapanesePath);

    public static TheoryData<string> Keys()
    {
        var data = new TheoryData<string>();
        foreach (var key in EnglishEntries.Keys.Order(StringComparer.Ordinal))
        {
            data.Add(key);
        }

        return data;
    }

    [Fact]
    public void 英語と日本語のキーが一致する()
    {
        var en = EnglishEntries.Keys.Order(StringComparer.Ordinal).ToArray();
        var ja = JapaneseEntries.Keys.Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(en, ja);
    }

    [Fact]
    public void 文字列は30件以上ある()
    {
        Assert.True(EnglishEntries.Count >= 30, $"{EnglishEntries.Count} 件");
    }

    [Fact]
    public void キーはCSharpの識別子として使える()
    {
        foreach (var key in EnglishEntries.Keys)
        {
            Assert.Matches(IdentifierPattern(), key);
        }
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 空の文言はない(string key)
    {
        Assert.False(string.IsNullOrWhiteSpace(EnglishEntries[key]), $"英語が空: {key}");
        Assert.False(string.IsNullOrWhiteSpace(JapaneseEntries[key]), $"日本語が空: {key}");
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 書式の差し込み位置が英語と日本語で同じ(string key)
    {
        Assert.Equal(Placeholders(EnglishEntries[key]), Placeholders(JapaneseEntries[key]));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 書式として正しい(string key)
    {
        foreach (var value in new[] { EnglishEntries[key], JapaneseEntries[key] })
        {
            var count = Placeholders(value).Length;
            var args = Enumerable.Range(0, count).Select(i => (object)i).ToArray();
            var formatted = string.Format(CultureInfo.InvariantCulture, value, args);
            Assert.NotNull(formatted);
        }
    }

    [Fact]
    public void 英語のresxに日本語の文字を書かない()
    {
        foreach (var (key, value) in EnglishEntries)
        {
            Assert.DoesNotMatch(JapaneseCharPattern(), value);
            Assert.True(key.Length > 0);
        }
    }

    [Fact]
    public void 日本語のresxは日本語に訳されている()
    {
        var translated = JapaneseEntries.Count(e => JapaneseCharPattern().IsMatch(e.Value));

        // 「OK」などの記号的な文言以外は日本語にする
        Assert.True(translated >= JapaneseEntries.Count - 3, $"{translated} / {JapaneseEntries.Count}");
    }

    [Fact]
    public void アプリ名は言語ごとに決まっている()
    {
        Assert.Equal("Un-deta", AppResources.ResourceManager.GetString("Home_AppTitle", English));
        Assert.Equal("うん、出た。", AppResources.ResourceManager.GetString("Home_AppTitle", Japanese));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 英語の文言が引ける(string key)
    {
        Assert.Equal(EnglishEntries[key], AppResources.ResourceManager.GetString(key, English));
        Assert.Equal(EnglishEntries[key], AppResources.ResourceManager.GetString(key, CultureInfo.InvariantCulture));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 日本語の文言が引ける(string key)
    {
        Assert.Equal(JapaneseEntries[key], AppResources.ResourceManager.GetString(key, Japanese));
        Assert.Equal(JapaneseEntries[key], AppResources.ResourceManager.GetString(key, CultureInfo.GetCultureInfo("ja")));
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de")]
    [InlineData("zh-Hans")]
    [InlineData("en-GB")]
    public void 日本語以外の言語では英語になる(string culture)
    {
        Assert.Equal(
            EnglishEntries["Common_Done"],
            AppResources.ResourceManager.GetString("Common_Done", CultureInfo.GetCultureInfo(culture)));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void 強い型付けのプロパティがある(string key)
    {
        var property = typeof(AppResources).GetProperty(key, BindingFlags.Public | BindingFlags.Static);

        Assert.NotNull(property);
        Assert.Equal(typeof(string), property.PropertyType);
    }

    [Fact]
    public void 強い型付けのクラスは公開されている()
    {
        Assert.True(typeof(AppResources).IsPublic);
        Assert.Equal("UnDeta.Core.Resources.Strings", typeof(AppResources).Namespace);
    }

    [Fact]
    public void プロパティは現在の表示言語で引ける()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = Japanese;
            Assert.Equal("出た", AppResources.Common_Done);

            CultureInfo.CurrentUICulture = English;
            Assert.Equal("Done", AppResources.Common_Done);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Fact]
    public void 日本語の衛星アセンブリが出力に含まれる()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "ja", "UnDeta.Core.resources.dll");

        Assert.True(File.Exists(path), path);
    }

    private static string[] Placeholders(string value) =>
        PlaceholderPattern().Matches(value)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

    [GeneratedRegex(@"(?<!\{)\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*$")]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"[぀-ヿ一-鿿！-～]")]
    private static partial Regex JapaneseCharPattern();
}
