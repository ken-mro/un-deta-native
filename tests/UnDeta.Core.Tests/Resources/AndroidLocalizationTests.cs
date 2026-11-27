using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace UnDeta.Core.Tests.Resources;

/// <summary>
/// Android の多言語設定（values / values-ja の strings.xml のアプリ名、locales_config.xml と android:localeConfig）の検査。
/// ファイルとして読むだけ（SPEC「多言語」: 英語「Un-deta」、日本語「うん、出た。」、Android 13 以降のアプリごとの言語）。
/// </summary>
public sealed partial class AndroidLocalizationTests
{
    private static readonly XNamespace AndroidNs = "http://schemas.android.com/apk/res/android";
    private const string AndroidDir = "src/UnDeta.App/Platforms/Android";
    private const string ResourcesDir = AndroidDir + "/Resources";
    private const string ManifestPath = AndroidDir + "/AndroidManifest.xml";
    private const string ActivityPath = AndroidDir + "/MainActivity.cs";
    private const string LocalesConfigPath = ResourcesDir + "/xml/locales_config.xml";

    public static TheoryData<string, string> AppNames() => new()
    {
        { "values", "Un-deta" },
        { "values-ja", "うん、出た。" },
    };

    [Theory]
    [MemberData(nameof(AppNames))]
    public void Strings_xml_has_app_name_for_each_language(string folder, string expected)
    {
        var strings = StringEntries(folder);

        Assert.Equal(expected, strings["app_name"]);
    }

    [Theory]
    [MemberData(nameof(AppNames))]
    public void Strings_xml_contains_only_app_name(string folder, string _)
    {
        var root = ReadXml($"{ResourcesDir}/{folder}/strings.xml").Root!;

        Assert.Equal("resources", root.Name.LocalName);
        Assert.Equal(["app_name"], root.Elements().Select(e => (string?)e.Attribute("name")).ToArray());
        Assert.All(root.Elements(), e => Assert.Equal("string", e.Name.LocalName));
    }

    [Theory]
    [MemberData(nameof(AppNames))]
    public void Strings_xml_is_utf8_without_bom_and_has_no_characters_aapt_must_escape(string folder, string _)
    {
        var bytes = File.ReadAllBytes(RepoFiles.PathOf($"{ResourcesDir}/{folder}/strings.xml"));
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM なしの UTF-8 にする");
        _ = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);

        foreach (var value in StringEntries(folder).Values)
        {
            // aapt2 では ' " @ ? が先頭や途中にあるとエスケープが要る。アプリ名には使わない
            Assert.DoesNotMatch(UnsafeCharsRegex(), value);
            Assert.Equal(value.Trim(), value);
        }
    }

    [Fact]
    public void Locales_config_lists_en_and_ja()
    {
        var root = ReadXml(LocalesConfigPath).Root!;

        Assert.Equal("locale-config", root.Name.LocalName);
        var locales = root.Elements("locale").Select(e => (string?)e.Attribute(AndroidNs + "name")).ToArray();
        Assert.Equal(["en", "ja"], locales);
    }

    [Fact]
    public void Each_listed_locale_has_app_name_resources()
    {
        var locales = ReadXml(LocalesConfigPath).Root!.Elements("locale").Select(e => (string)e.Attribute(AndroidNs + "name")!);

        foreach (var locale in locales)
        {
            // 英語は既定の values、それ以外は values-<言語>
            var folder = locale == "en" ? "values" : $"values-{locale}";
            Assert.True(StringEntries(folder).ContainsKey("app_name"), $"{folder}/strings.xml に app_name がありません");
        }
    }

    [Fact]
    public void Manifest_application_points_to_locales_config()
    {
        var application = ReadXml(ManifestPath).Root!.Element("application")!;

        Assert.Equal("@xml/locales_config", (string?)application.Attribute(AndroidNs + "localeConfig"));
    }

    [Fact]
    public void Manifest_application_label_uses_app_name_resource()
    {
        var application = ReadXml(ManifestPath).Root!.Element("application")!;

        Assert.Equal("@string/app_name", (string?)application.Attribute(AndroidNs + "label"));
    }

    [Fact]
    public void Main_activity_label_is_not_a_literal()
    {
        var source = RepoFiles.ReadText(ActivityPath);
        var match = ActivityLabelRegex().Match(source);

        // Label を書くならリソース参照にする（書かなければ application の label が使われる）
        if (match.Success)
        {
            Assert.Equal("@string/app_name", match.Groups["value"].Value);
        }
    }

    private static XDocument ReadXml(string relativePath) => XDocument.Parse(RepoFiles.ReadText(relativePath));

    private static Dictionary<string, string> StringEntries(string folder)
    {
        var root = ReadXml($"{ResourcesDir}/{folder}/strings.xml").Root!;
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in root.Elements("string"))
        {
            var name = (string?)e.Attribute("name");
            Assert.False(string.IsNullOrEmpty(name));
            Assert.True(result.TryAdd(name!, e.Value), $"{name} が重複しています");
        }

        return result;
    }

    [GeneratedRegex("""['"@?\\]""")]
    private static partial Regex UnsafeCharsRegex();

    [GeneratedRegex(@"\bLabel\s*=\s*""(?<value>[^""]*)""")]
    private static partial Regex ActivityLabelRegex();
}
