using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace UnDeta.Core.Tests.Resources;

/// <summary>
/// iOS の多言語設定（Info.plist の CFBundleLocalizations と、en.lproj / ja.lproj の InfoPlist.strings のアプリ名）の検査。
/// ファイルとして読むだけ（SPEC「多言語」: 英語「Un-deta」、日本語「うん、出た。」）。
/// </summary>
public sealed partial class IosLocalizationTests
{
    private const string PlistPath = "src/UnDeta.App/Platforms/iOS/Info.plist";
    private const string IosResources = "src/UnDeta.App/Platforms/iOS/Resources";

    public static TheoryData<string, string> AppNames() => new()
    {
        { "en", "Un-deta" },
        { "ja", "うん、出た。" },
    };

    private static XElement PlistDict()
    {
        var doc = XDocument.Parse(RepoFiles.ReadText(PlistPath));
        return doc.Root!.Element("dict")!;
    }

    /// <summary>plist の dict からキーの次の要素（値）を取り出す。</summary>
    private static XElement? ValueOf(XElement dict, string key) =>
        dict.Elements("key").FirstOrDefault(k => k.Value == key)?.ElementsAfterSelf().FirstOrDefault();

    [Fact]
    public void Info_plist_lists_en_and_ja_in_CFBundleLocalizations()
    {
        var value = ValueOf(PlistDict(), "CFBundleLocalizations");

        Assert.NotNull(value);
        Assert.Equal("array", value!.Name.LocalName);
        var langs = value.Elements("string").Select(e => e.Value).ToArray();
        Assert.Equal(["en", "ja"], langs);
    }

    [Fact]
    public void Info_plist_development_region_is_english()
    {
        var value = ValueOf(PlistDict(), "CFBundleDevelopmentRegion");

        Assert.NotNull(value);
        Assert.Equal("string", value!.Name.LocalName);
        Assert.Equal("en", value.Value);
    }

    [Theory]
    [MemberData(nameof(AppNames))]
    public void InfoPlist_strings_has_app_name_for_each_language(string lang, string expected)
    {
        var entries = ParseStrings(ReadStrings(lang));

        Assert.Equal(expected, entries["CFBundleDisplayName"]);
        Assert.Equal(expected, entries["CFBundleName"]);
    }

    [Theory]
    [MemberData(nameof(AppNames))]
    public void InfoPlist_strings_contains_only_app_name_keys(string lang, string _)
    {
        var entries = ParseStrings(ReadStrings(lang));

        Assert.Equal(["CFBundleDisplayName", "CFBundleName"], entries.Keys.Order(StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [MemberData(nameof(AppNames))]
    public void InfoPlist_strings_is_utf8_without_bom_and_every_line_is_valid(string lang, string _)
    {
        var bytes = File.ReadAllBytes(StringsPath(lang));
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM なしの UTF-8 にする");
        var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || (line.StartsWith("/*", StringComparison.Ordinal) && line.EndsWith("*/", StringComparison.Ordinal)))
            {
                continue;
            }

            Assert.Matches(EntryRegex(), line);
        }
    }

    [Fact]
    public void Each_listed_localization_has_an_lproj_folder()
    {
        var langs = ValueOf(PlistDict(), "CFBundleLocalizations")!.Elements("string").Select(e => e.Value);

        foreach (var lang in langs)
        {
            Assert.True(File.Exists(StringsPath(lang)), $"{lang}.lproj/InfoPlist.strings がありません");
        }
    }

    private static string StringsPath(string lang) => RepoFiles.PathOf($"{IosResources}/{lang}.lproj/InfoPlist.strings");

    private static string ReadStrings(string lang) => File.ReadAllText(StringsPath(lang), Encoding.UTF8);

    private static Dictionary<string, string> ParseStrings(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in EntryRegex().Matches(text))
        {
            Assert.True(result.TryAdd(m.Groups["key"].Value, m.Groups["value"].Value), $"キー {m.Groups["key"].Value} が重複しています");
        }

        return result;
    }

    // "Key" = "Value"; （値に " と \ は使わない）
    [GeneratedRegex("""^\s*"(?<key>[A-Za-z]+)"\s*=\s*"(?<value>[^"\\]+)"\s*;\s*$""", RegexOptions.Multiline)]
    private static partial Regex EntryRegex();
}
