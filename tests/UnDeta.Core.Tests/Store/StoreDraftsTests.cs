using System.Globalization;
using System.Text.RegularExpressions;
using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Store;

/// <summary>
/// ストア申請用の下書き（docs/store/）。App Store の「App のプライバシー」＝データの収集なし、
/// Google Play の「データセーフティ」＝収集・共有なしの回答案と、説明文 ja/en。
/// 文字数の上限、アプリ名・問い合わせ先・医療機器ではない旨の一致、効能表現がないこと、
/// 回答案が実装の事実（権限なし・プライバシーマニフェストで収集・トラッキングなし）と食い違わないことを確かめる。
/// </summary>
public sealed partial class StoreDraftsTests
{
    private const string AppPrivacyPath = "docs/store/app-store-privacy.md";
    private const string DataSafetyPath = "docs/store/google-play-data-safety.md";
    private const string ListingJaPath = "docs/store/listing.ja.md";
    private const string ListingEnPath = "docs/store/listing.en.md";

    public static TheoryData<string> AllPaths => new() { AppPrivacyPath, DataSafetyPath, ListingJaPath, ListingEnPath };

    public static TheoryData<string> ListingPaths => new() { ListingJaPath, ListingEnPath };

    [Theory]
    [MemberData(nameof(AllPaths))]
    public void 下書きのファイルがある(string path)
    {
        Assert.True(File.Exists(RepoFiles.PathOf(path)), $"{path} がありません");
    }

    // ---- 説明文 ----

    [Theory]
    [MemberData(nameof(ListingPaths))]
    public void 説明文_必要な項目がそろっている(string path)
    {
        var sections = Sections(RepoFiles.ReadText(path));
        foreach (var key in new[] { "app-name", "subtitle", "promotional-text", "keywords", "short-description", "description", "contact-email" })
        {
            Assert.True(sections.ContainsKey(key), $"{path} に {key} がありません");
            Assert.False(string.IsNullOrWhiteSpace(sections[key]), $"{path} の {key} が空です");
        }
    }

    [Theory]
    [InlineData(ListingJaPath, "app-name", 30)]
    [InlineData(ListingJaPath, "subtitle", 30)]
    [InlineData(ListingJaPath, "promotional-text", 170)]
    [InlineData(ListingJaPath, "keywords", 100)]
    [InlineData(ListingJaPath, "short-description", 80)]
    [InlineData(ListingJaPath, "description", 4000)]
    [InlineData(ListingEnPath, "app-name", 30)]
    [InlineData(ListingEnPath, "subtitle", 30)]
    [InlineData(ListingEnPath, "promotional-text", 170)]
    [InlineData(ListingEnPath, "keywords", 100)]
    [InlineData(ListingEnPath, "short-description", 80)]
    [InlineData(ListingEnPath, "description", 4000)]
    public void 説明文_ストアの文字数の上限に収まる(string path, string key, int max)
    {
        var text = Sections(RepoFiles.ReadText(path))[key];
        var length = new StringInfo(text).LengthInTextElements;
        Assert.True(length <= max, $"{path} の {key} が {length} 文字（上限 {max}）");
    }

    [Theory]
    [MemberData(nameof(ListingPaths))]
    public void 説明文_キーワードはカンマ区切りで空白や重複がない(string path)
    {
        var keywords = Sections(RepoFiles.ReadText(path))["keywords"];
        Assert.DoesNotContain(", ", keywords, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", keywords, StringComparison.Ordinal);
        var items = keywords.Split(',');
        Assert.All(items, k => Assert.False(string.IsNullOrWhiteSpace(k)));
        Assert.Equal(items.Length, items.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData(ListingJaPath, "うん、出た。", "src/UnDeta.App/Platforms/Android/Resources/values-ja/strings.xml", "src/UnDeta.App/Platforms/iOS/Resources/ja.lproj/InfoPlist.strings")]
    [InlineData(ListingEnPath, "Un-deta", "src/UnDeta.App/Platforms/Android/Resources/values/strings.xml", "src/UnDeta.App/Platforms/iOS/Resources/en.lproj/InfoPlist.strings")]
    public void 説明文_アプリ名がアプリの表示名と同じ(string path, string name, string androidStrings, string iosStrings)
    {
        Assert.Equal(name, Sections(RepoFiles.ReadText(path))["app-name"]);
        Assert.Contains($">{name}</string>", RepoFiles.ReadText(androidStrings), StringComparison.Ordinal);
        Assert.Contains($"\"{name}\"", RepoFiles.ReadText(iosStrings), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(ListingPaths))]
    public void 説明文_問い合わせ先がアプリと同じ(string path)
    {
        Assert.Equal(ExternalLinks.ContactEmail, Sections(RepoFiles.ReadText(path))["contact-email"]);
    }

    [Theory]
    [InlineData("医療機器ではありません")]
    [InlineData("診断")]
    [InlineData("この端末の中だけ")]
    [InlineData("インターネット")]
    [InlineData("1タップ")]
    [InlineData("「出た」")]
    [InlineData("「ちょっと出た」")]
    [InlineData("カレンダー")]
    [InlineData("ヒートマップ")]
    [InlineData("バックアップ")]
    [InlineData("ダークモード")]
    [InlineData("日本語")]
    public void 日本語の説明文_必要な内容がある(string text)
    {
        Assert.Contains(text, Sections(RepoFiles.ReadText(ListingJaPath))["description"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not a medical device")]
    [InlineData("diagnosis")]
    [InlineData("only on this device")]
    [InlineData("internet")]
    [InlineData("one tap")]
    [InlineData("\"Done\"")]
    [InlineData("\"A little\"")]
    [InlineData("calendar")]
    [InlineData("heatmap")]
    [InlineData("backup")]
    [InlineData("Dark mode")]
    [InlineData("Japanese")]
    public void 英語の説明文_必要な内容がある(string text)
    {
        Assert.Contains(text, Sections(RepoFiles.ReadText(ListingEnPath))["description"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 説明文の状態名はアプリの表示と同じ()
    {
        var ja = RepoFiles.ReadText("src/UnDeta.Core/Resources/Strings/AppResources.ja.resx");
        var en = RepoFiles.ReadText("src/UnDeta.Core/Resources/Strings/AppResources.resx");
        Assert.Contains("<value>出た</value>", ja, StringComparison.Ordinal);
        Assert.Contains("<value>ちょっと出た</value>", ja, StringComparison.Ordinal);
        Assert.Contains("<value>Done</value>", en, StringComparison.Ordinal);
        Assert.Contains("<value>A little</value>", en, StringComparison.Ordinal);
    }

    // ---- 効能表現 ----

    [Theory]
    [MemberData(nameof(AllPaths))]
    public void 効能をうたう表現がない(string path)
    {
        var text = RepoFiles.ReadText(path);
        Assert.DoesNotMatch(new Regex("便秘|健康|改善|解消|治る|治療できる|整腸|腸活|デトックス|ダイエット"), text);
        Assert.DoesNotMatch(
            new Regex(@"constipation|\bcures?\b|\btreats?\b|relieve|improve|\bhealth(y|ier)?\b|wellness|detox|weight loss|gut health", RegexOptions.IgnoreCase),
            text);
    }

    // ---- App Store「App のプライバシー」 ----

    [Theory]
    [InlineData("データの収集なし")]
    [InlineData("Data Not Collected")]
    [InlineData("トラッキング")]
    [InlineData("PrivacyInfo.xcprivacy")]
    [InlineData("プライバシーポリシーの URL")]
    [InlineData("サポート URL")]
    public void AppStoreの回答案_必要な内容がある(string text)
    {
        Assert.Contains(text, RepoFiles.ReadText(AppPrivacyPath), StringComparison.Ordinal);
    }

    [Fact]
    public void AppStoreの回答案_データを収集するかの答えがいいえ()
    {
        var text = RepoFiles.ReadText(AppPrivacyPath);
        Assert.Matches(new Regex(@"Do you or your third-party partners collect data from this app\?.*\n.*\*\*No\*\*"), text);
    }

    [Fact]
    public void AppStoreの回答案はプライバシーマニフェストと食い違わない()
    {
        // 収集なし・トラッキングなしと答えるので、マニフェストにも収集するデータの種類・トラッキング先がないこと
        var manifest = Regex.Replace(
            RepoFiles.ReadText("src/UnDeta.App/Platforms/iOS/Resources/PrivacyInfo.xcprivacy"),
            "<!--.*?-->",
            string.Empty,
            RegexOptions.Singleline);
        Assert.DoesNotContain("NSPrivacyCollectedDataType<", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("NSPrivacyTrackingDomains", manifest, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"<key>NSPrivacyTracking</key>\s*<true\s*/>"), manifest);
    }

    // ---- Google Play「データセーフティ」 ----

    [Theory]
    [InlineData("収集")]
    [InlineData("共有")]
    [InlineData("INTERNET")]
    [InlineData("プライバシーポリシーの URL")]
    [InlineData("広告")]
    public void データセーフティの回答案_必要な内容がある(string text)
    {
        Assert.Contains(text, RepoFiles.ReadText(DataSafetyPath), StringComparison.Ordinal);
    }

    [Fact]
    public void データセーフティの回答案_収集や共有をするかの答えがいいえ()
    {
        var text = RepoFiles.ReadText(DataSafetyPath);
        Assert.Matches(new Regex(@"Does your app collect or share any of the required user data types\?.*\n.*\*\*No\*\*"), text);
        Assert.Matches(new Regex(@"Does your app contain ads\?.*\n.*\*\*No\*\*"), text);
    }

    [Fact]
    public void データセーフティの回答案は権限の設定と食い違わない()
    {
        // 「インターネットに接続しない・権限なし」と答えるので、AndroidManifest に uses-permission が1つもないこと
        var manifest = RepoFiles.ReadText("src/UnDeta.App/Platforms/Android/AndroidManifest.xml");
        Assert.DoesNotContain("uses-permission", manifest, StringComparison.Ordinal);
    }

    /// <summary>「## key …」の見出しごとの本文（引用「&gt;」の注記と空行の前後を除く）。</summary>
    private static Dictionary<string, string> Sections(string markdown)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in SectionRegex().Matches(markdown.Replace("\r\n", "\n", StringComparison.Ordinal)))
        {
            var lines = m.Groups["body"].Value.Split('\n').Where(l => !l.TrimStart().StartsWith('>'));
            result[m.Groups["key"].Value] = string.Join("\n", lines).Trim();
        }

        return result;
    }

    [GeneratedRegex(@"^## (?<key>[a-z-]+)[^\n]*\n(?<body>.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex SectionRegex();
}
