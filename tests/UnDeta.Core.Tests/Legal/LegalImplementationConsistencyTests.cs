using System.Globalization;
using System.Text.RegularExpressions;
using UnDeta.Core.Backup;
using UnDeta.Core.Formatting;
using UnDeta.Core.Legal;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.Services;
using static UnDeta.Core.Tests.Legal.LegalHtml;

namespace UnDeta.Core.Tests.Legal;

/// <summary>
/// 規約・ポリシーの記述と実装の整合（SPEC「利用規約・プライバシーポリシー」: 実装と矛盾する記述をしないこと）。
/// 「インターネットに接続しない」↔ 権限・ネットワーク API・解析 SDK なし、「OS のバックアップに含まれうる」↔ allowBackup、
/// 問い合わせ先 ↔ <see cref="ExternalLinks.ContactEmail"/>、リンク ↔ <see cref="LegalLinkPolicy"/>、題名 ↔ resx、
/// 「外部の資源を読まない」↔ CSP と URL の出現箇所、ja / en の見出し・制定日の対応を結ぶ。
/// </summary>
public sealed partial class LegalImplementationConsistencyTests
{
    private const string LegalDir = "src/UnDeta.App/Resources/Raw/legal";
    private const string AndroidManifest = "src/UnDeta.App/Platforms/Android/AndroidManifest.xml";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");

    public static TheoryData<LegalDocument, DisplayLanguage> AllDocuments => new()
    {
        { LegalDocument.Terms, DisplayLanguage.Japanese },
        { LegalDocument.Terms, DisplayLanguage.English },
        { LegalDocument.Privacy, DisplayLanguage.Japanese },
        { LegalDocument.Privacy, DisplayLanguage.English },
    };

    private static string Read(LegalDocument doc, DisplayLanguage lang) =>
        RepoFiles.ReadText("src/UnDeta.App/Resources/Raw/" + LegalDocuments.AssetPath(doc, lang));

    private static string Privacy(DisplayLanguage lang) => Read(LegalDocument.Privacy, lang);

    // ---- 外部送信なし ----

    [Fact]
    public void インターネットに接続しないと書いている()
    {
        Assert.Contains("インターネットへの接続を行いません", BodyText(Privacy(DisplayLanguage.Japanese)), StringComparison.Ordinal);
        Assert.Contains("does not connect to the internet", BodyText(Privacy(DisplayLanguage.English)), StringComparison.Ordinal);
    }

    [Fact]
    public void 接続しない記述どおり_Androidは権限を1つも求めない()
    {
        var manifest = WithoutXmlComments(RepoFiles.ReadText(AndroidManifest));
        Assert.DoesNotContain("<uses-permission", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("android.permission.", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void 接続しない記述どおり_アプリのコードはネットワークAPIを使わない()
    {
        foreach (var file in SourceFiles("*.cs"))
        {
            var code = File.ReadAllText(file);
            Assert.False(NetworkApiRegex().IsMatch(code), file);
        }
    }

    [Fact]
    public void 解析やクラッシュレポートを組み込まない記述どおり_そうしたパッケージがない()
    {
        var props = RepoFiles.ReadText("Directory.Packages.props");
        var ids = PackageIdRegex().Matches(props).Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(ids);
        foreach (var id in ids)
        {
            Assert.False(TrackingPackageRegex().IsMatch(id), id);
        }
    }

    [Fact]
    public void 同梱HTMLは本文中のURLをリンク先としてしか持たない()
    {
        foreach (var (doc, lang) in Pairs())
        {
            var html = Read(doc, lang);
            Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
            var httpsCount = Regex.Matches(html, "https://", RegexOptions.IgnoreCase).Count;
            var httpsHrefCount = Hrefs(html).Count(h => h.StartsWith("https://", StringComparison.Ordinal));
            Assert.Equal(httpsHrefCount, httpsCount);
        }
    }

    [Theory]
    [MemberData(nameof(AllDocuments))]
    public void 外部の資源を読まない_CSPは同梱のスタイルだけを許す(LegalDocument doc, DisplayLanguage lang)
    {
        var html = Read(doc, lang);
        var csp = CspRegex().Matches(html);
        Assert.Single(csp);
        Assert.Equal("default-src 'none'; style-src 'unsafe-inline'", csp[0].Groups[1].Value);
    }

    [Fact]
    public void legalフォルダには4つのHTMLだけがある()
    {
        var expected = Pairs().Select(p => Path.GetFileName(LegalDocuments.AssetPath(p.Doc, p.Lang))).Order().ToList();
        var actual = Directory.GetFiles(RepoFiles.PathOf(LegalDir)).Select(f => Path.GetFileName(f)!).Order().ToList();
        Assert.Equal(expected, actual);
    }

    // ---- OS のバックアップ ----

    [Fact]
    public void OSのバックアップに含まれうると書いている()
    {
        var ja = BodyText(Privacy(DisplayLanguage.Japanese));
        var en = BodyText(Privacy(DisplayLanguage.English));
        Assert.Contains("設定を変更していません", ja, StringComparison.Ordinal);
        Assert.Contains("含まれることがあります", ja, StringComparison.Ordinal);
        Assert.Matches(new Regex("does not change", RegexOptions.IgnoreCase), en);
        Assert.Contains("may be included", en, StringComparison.Ordinal);
    }

    [Fact]
    public void OSのバックアップの記述どおり_Androidの自動バックアップを止めたり絞ったりしない()
    {
        var manifest = WithoutXmlComments(RepoFiles.ReadText(AndroidManifest));
        Assert.Contains("android:allowBackup=\"true\"", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("fullBackupContent", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("dataExtractionRules", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("android:backupAgent", manifest, StringComparison.Ordinal);
        foreach (var file in SourceFiles("*.cs"))
        {
            var code = File.ReadAllText(file);
            Assert.DoesNotContain("AllowBackup = false", code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OSのバックアップの記述どおり_iOSでバックアップの対象から外さない()
    {
        foreach (var file in SourceFiles("*.cs").Concat(SourceFiles("*.plist")))
        {
            var text = File.ReadAllText(file);
            Assert.False(ExcludeFromBackupRegex().IsMatch(text), file);
        }
    }

    // ---- バックアップファイル ----

    [Fact]
    public void 保存先は利用者が選ぶ記述どおり_書き出しはOSの共有画面に渡す()
    {
        var share = RepoFiles.ReadText("src/UnDeta.App/Services/MauiFileShareService.cs");
        Assert.Contains("Share.Default.RequestAsync", share, StringComparison.Ordinal);
        Assert.Contains("ShareFileRequest", share, StringComparison.Ordinal);
    }

    [Fact]
    public void 復元前の退避は端末内に1つだけの記述どおり_決まった1つのパスに上書きする()
    {
        Assert.Contains("1つだけ自動で保存", BodyText(Privacy(DisplayLanguage.Japanese)), StringComparison.Ordinal);
        Assert.Matches(new Regex("only one|a single", RegexOptions.IgnoreCase), BodyText(Privacy(DisplayLanguage.English)));

        var root = Path.Combine(Path.GetTempPath(), "appdata-" + Guid.NewGuid().ToString("N"));
        var path = BackupRestorer.SafetyBackupPathFor(root);
        Assert.Equal(
            Path.Combine(root, BackupRestorer.SafetyBackupDirectoryName, BackupRestorer.SafetyBackupFileName),
            path);
        Assert.Equal(path, BackupRestorer.SafetyBackupPathFor(root));
    }

    [Fact]
    public void 記録の状態の呼び名がアプリの表示と同じ()
    {
        var ja = BodyText(Privacy(DisplayLanguage.Japanese));
        var en = BodyText(Privacy(DisplayLanguage.English));
        Assert.Contains("「" + AppResources.ResourceManager.GetString(nameof(AppResources.Common_Done), Japanese) + "」", ja, StringComparison.Ordinal);
        Assert.Contains("「" + AppResources.ResourceManager.GetString(nameof(AppResources.Common_Little), Japanese) + "」", ja, StringComparison.Ordinal);
        Assert.Contains("\"" + AppResources.ResourceManager.GetString(nameof(AppResources.Common_Done), English) + "\"", en, StringComparison.Ordinal);
        Assert.Contains("\"" + AppResources.ResourceManager.GetString(nameof(AppResources.Common_Little), English) + "\"", en, StringComparison.Ordinal);
    }

    // ---- 問い合わせ先・リンク ----

    [Theory]
    [MemberData(nameof(AllDocuments))]
    public void 問い合わせ先はアプリと同じアドレスだけ(LegalDocument doc, DisplayLanguage lang)
    {
        var html = Read(doc, lang);
        var mailtos = Hrefs(html).Where(h => h.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(mailtos);
        Assert.All(mailtos, m => Assert.Equal("mailto:" + ExternalLinks.ContactEmail, m));

        // 本文に書いたメールアドレスもすべて同じもの
        var addresses = EmailRegex().Matches(BodyText(html)).Select(m => m.Value).Distinct().ToList();
        Assert.Equal(new[] { ExternalLinks.ContactEmail }, addresses);
    }

    [Theory]
    [MemberData(nameof(AllDocuments))]
    public void リンクはどれもWebViewの判定で止められない(LegalDocument doc, DisplayLanguage lang)
    {
        foreach (var href in Hrefs(Read(doc, lang)))
        {
            // ページ内のリンクは読み込み先の URL に付く形で判定される
            var url = href.StartsWith('#') ? "about:blank" + href : href;
            var decision = LegalLinkPolicy.Decide(url, documentLoaded: true);
            Assert.True(decision.Action != LegalLinkAction.Block, href);
            if (href.StartsWith("mailto:", StringComparison.Ordinal))
            {
                Assert.Equal(LegalLinkAction.ComposeEmail, decision.Action);
                Assert.Equal(ExternalLinks.ContactEmail, decision.EmailAddress);
            }
            else if (href.StartsWith("https://", StringComparison.Ordinal))
            {
                Assert.Equal(LegalLinkAction.OpenBrowser, decision.Action);
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllDocuments))]
    public void ページ内のリンク先の見出しがある(LegalDocument doc, DisplayLanguage lang)
    {
        var html = Read(doc, lang);
        var ids = IdRegex().Matches(html).Select(m => m.Groups[1].Value).ToHashSet();
        foreach (var href in Hrefs(html).Where(h => h.StartsWith('#')))
        {
            Assert.Contains(href[1..], ids);
        }
    }

    // ---- 題名・見出し・制定日 ----

    [Theory]
    [MemberData(nameof(AllDocuments))]
    public void 題名はアプリの画面の題名と同じ(LegalDocument doc, DisplayLanguage lang)
    {
        var html = Read(doc, lang);
        var key = doc == LegalDocument.Terms ? nameof(AppResources.About_TermsTitle) : nameof(AppResources.About_PrivacyTitle);
        var expected = AppResources.ResourceManager.GetString(key, lang == DisplayLanguage.Japanese ? Japanese : English);
        Assert.Equal(expected, TitleRegex().Match(html).Groups[1].Value);
        Assert.Equal(expected, H1Regex().Match(html).Groups[1].Value);
    }

    [Theory]
    [InlineData(LegalDocument.Terms)]
    [InlineData(LegalDocument.Privacy)]
    public void 日英の見出しのidが同じ順でそろう(LegalDocument doc)
    {
        var ja = H2IdRegex().Matches(Read(doc, DisplayLanguage.Japanese)).Select(m => m.Groups[1].Value).ToList();
        var en = H2IdRegex().Matches(Read(doc, DisplayLanguage.English)).Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(ja);
        Assert.Equal(ja, en);
        Assert.Equal(ja.Count, Headings(Read(doc, DisplayLanguage.Japanese)).Count);
        Assert.Contains("contact", ja);
        Assert.Contains("changes", ja);
    }

    [Theory]
    [InlineData(LegalDocument.Terms)]
    [InlineData(LegalDocument.Privacy)]
    public void 日英の制定日が同じ日(LegalDocument doc)
    {
        var ja = JaDateRegex().Match(BodyText(Read(doc, DisplayLanguage.Japanese)));
        var en = EnDateRegex().Match(BodyText(Read(doc, DisplayLanguage.English)));
        Assert.True(ja.Success);
        Assert.True(en.Success);
        var jaDate = new DateOnly(int.Parse(ja.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(ja.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(ja.Groups[3].Value, CultureInfo.InvariantCulture));
        var enDate = DateOnly.ParseExact(en.Groups[1].Value, "MMMM d, yyyy", CultureInfo.InvariantCulture);
        Assert.Equal(jaDate, enDate);
    }

    // ---- 道具 ----

    private static IEnumerable<(LegalDocument Doc, DisplayLanguage Lang)> Pairs()
    {
        foreach (var doc in new[] { LegalDocument.Terms, LegalDocument.Privacy })
        {
            foreach (var lang in new[] { DisplayLanguage.Japanese, DisplayLanguage.English })
            {
                yield return (doc, lang);
            }
        }
    }

    /// <summary>アプリ本体（App と Core）のソース。bin / obj は除く。</summary>
    private static IEnumerable<string> SourceFiles(string pattern)
    {
        foreach (var project in new[] { "src/UnDeta.App", "src/UnDeta.Core" })
        {
            foreach (var file in Directory.EnumerateFiles(RepoFiles.PathOf(project), pattern, SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(RepoFiles.Root, file).Replace(Path.DirectorySeparatorChar, '/');
                if (rel.Contains("/bin/", StringComparison.Ordinal) || rel.Contains("/obj/", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return file;
            }
        }
    }

    private static string WithoutXmlComments(string xml) => XmlCommentRegex().Replace(xml, string.Empty);

    [GeneratedRegex(@"\b(HttpClient|HttpWebRequest|WebRequest|WebClient|TcpClient|UdpClient|ClientWebSocket|WebSocket|System\.Net\.Http|System\.Net\.Sockets|Dns\.GetHost)\b")]
    private static partial Regex NetworkApiRegex();

    [GeneratedRegex("PackageVersion Include=\"([^\"]+)\"")]
    private static partial Regex PackageIdRegex();

    [GeneratedRegex("analytic|telemetry|insights|crash|sentry|firebase|appcenter|bugsnag|raygun|mixpanel|amplitude|admob|googleads", RegexOptions.IgnoreCase)]
    private static partial Regex TrackingPackageRegex();

    [GeneratedRegex("NSUrlIsExcludedFromBackupKey|NSURLIsExcludedFromBackupKey|ExcludedFromBackup|SetResourceValue")]
    private static partial Regex ExcludeFromBackupRegex();

    [GeneratedRegex("http-equiv=\"Content-Security-Policy\" content=\"([^\"]*)\"")]
    private static partial Regex CspRegex();

    [GeneratedRegex(@"[A-Za-z0-9._+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailRegex();

    [GeneratedRegex("\\sid=\"([^\"]+)\"")]
    private static partial Regex IdRegex();

    [GeneratedRegex("<h2 id=\"([^\"]+)\"")]
    private static partial Regex H2IdRegex();

    [GeneratedRegex("<title>([^<]*)</title>")]
    private static partial Regex TitleRegex();

    [GeneratedRegex("<h1>([^<]*)</h1>")]
    private static partial Regex H1Regex();

    [GeneratedRegex(@"制定日: (20\d\d)年(\d{1,2})月(\d{1,2})日")]
    private static partial Regex JaDateRegex();

    [GeneratedRegex(@"Established: ([A-Z][a-z]+ \d{1,2}, 20\d\d)")]
    private static partial Regex EnDateRegex();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XmlCommentRegex();
}
