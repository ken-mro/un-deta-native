using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnDeta.Core.Layout;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// セーフエリア（SPEC「折りたたみ端末・大画面・回転」: ノッチ・Dynamic Island・ステータスバー・ナビゲーションバー・
/// 切り欠きに操作要素が重ならない）。どの値を使うかは <see cref="SafeAreaPolicy"/>（Core）が決め、
/// 各画面の XAML がそれを明示していること、セーフエリアを無視する設定がどこにもないことを、ファイルを読んで確かめる。
/// </summary>
public sealed partial class SafeAreaTests
{
    private const string AppDir = "src/UnDeta.App";

    private static readonly string[] Pages =
    [
        AppDir + "/MainPage.xaml",
        AppDir + "/BackupPage.xaml",
        AppDir + "/AboutPage.xaml",
        AppDir + "/LegalPage.xaml",
        AppDir + "/DayRecordSheetPage.xaml",
    ];

    private static readonly string[] TextInputElements = ["Editor", "Entry", "SearchBar"];

    private static IEnumerable<string> FilesUnder(string relativeDir, params string[] extensions) =>
        Directory.EnumerateFiles(RepoFiles.PathOf(relativeDir), "*", SearchOption.AllDirectories)
            .Where(p => extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    [Fact]
    public void Page_without_text_input_stays_out_of_bars_and_cutouts()
    {
        Assert.Equal("Container", SafeAreaPolicy.ForPage(hasTextInput: false));
    }

    [Fact]
    public void Page_with_text_input_also_avoids_the_keyboard()
    {
        // All = Container（バー・切り欠き）＋ SoftInput（キーボード）。貼り付け欄がキーボードに隠れない
        Assert.Equal("All", SafeAreaPolicy.ForPage(hasTextInput: true));
    }

    [Fact]
    public void Policy_never_returns_edge_to_edge()
    {
        Assert.NotEqual("None", SafeAreaPolicy.ForPage(false));
        Assert.NotEqual("None", SafeAreaPolicy.ForPage(true));
        Assert.NotEqual("Default", SafeAreaPolicy.ForPage(false));
        Assert.NotEqual("Default", SafeAreaPolicy.ForPage(true));
    }

    [Fact]
    public void Every_content_page_is_listed()
    {
        var pages = FilesUnder(AppDir, ".xaml")
            .Where(p => XDocument.Load(p).Root!.Name.LocalName == "ContentPage")
            .Select(p => Path.GetRelativePath(RepoFiles.Root, p).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal);

        Assert.Equal(Pages.Order(StringComparer.Ordinal), pages);
    }

    [Theory]
    [MemberData(nameof(PageData))]
    public void Page_declares_safe_area_from_policy(string page)
    {
        var root = XDocument.Load(RepoFiles.PathOf(page)).Root!;
        var hasTextInput = root.Descendants().Any(e => TextInputElements.Contains(e.Name.LocalName));

        var value = (string?)root.Attribute("SafeAreaEdges");

        Assert.True(value is not null, $"{page} の ContentPage に SafeAreaEdges を明示する（既定値に頼らない）");
        Assert.Equal(SafeAreaPolicy.ForPage(hasTextInput), value);
    }

    public static TheoryData<string> PageData() => new(Pages);

    [Fact]
    public void Backup_page_has_text_input_so_it_avoids_the_keyboard()
    {
        // 前提の確認: 貼り付け欄（Editor）があるのはバックアップ画面
        var root = XDocument.Load(RepoFiles.PathOf(AppDir + "/BackupPage.xaml")).Root!;
        Assert.Contains(root.Descendants(), e => e.Name.LocalName == "Editor");
        Assert.Equal("All", (string?)root.Attribute("SafeAreaEdges"));
    }

    [Fact]
    public void No_element_opts_out_of_the_safe_area_in_xaml()
    {
        foreach (var file in FilesUnder(AppDir, ".xaml"))
        {
            foreach (var e in XDocument.Load(file).Descendants())
            {
                foreach (var a in e.Attributes())
                {
                    var name = a.Name.LocalName;
                    if (name.EndsWith("SafeAreaEdges", StringComparison.Ordinal))
                    {
                        Assert.DoesNotContain("None", a.Value, StringComparison.Ordinal);
                    }

                    Assert.False(name == "IgnoreSafeArea" && a.Value == "True", $"{file}: IgnoreSafeArea は使わない");
                    Assert.False(name.EndsWith("UseSafeArea", StringComparison.Ordinal) && a.Value == "False", $"{file}: UseSafeArea=False は使わない");
                }
            }
        }
    }

    [GeneratedRegex(@"SafeAreaEdges\s*=\s*SafeAreaEdges\.None|SafeAreaRegions\.None|IgnoreSafeArea\s*=\s*true|SetUseSafeArea\s*\(\s*false|UseSafeArea\s*=\s*false")]
    private static partial Regex OptOutInCode();

    [Fact]
    public void No_code_opts_out_of_the_safe_area()
    {
        foreach (var file in FilesUnder(AppDir, ".cs"))
        {
            Assert.False(OptOutInCode().IsMatch(File.ReadAllText(file)), $"{file}: コードでセーフエリアを無視しない");
        }
    }

    [GeneratedRegex(@"FLAG_LAYOUT_NO_LIMITS|LayoutNoLimits|LayoutInDisplayCutoutMode|SetDecorFitsSystemWindows|Hide\s*\(\s*WindowInsetsCompat|SYSTEM_UI_FLAG_FULLSCREEN|SystemUiFlags\.Fullscreen")]
    private static partial Regex AndroidInsetOverride();

    [Fact]
    public void Android_code_does_not_override_insets_or_cutout_mode()
    {
        // 端末の切り欠き・システムバーの扱いは MAUI（SafeAreaEdges）に任せ、Activity 側で上書き・非表示にしない
        foreach (var file in FilesUnder(AppDir + "/Platforms/Android", ".cs", ".xml"))
        {
            Assert.False(AndroidInsetOverride().IsMatch(File.ReadAllText(file)), $"{file}: インセット・切り欠きの扱いを上書きしない");
        }
    }

    [Fact]
    public void Ios_does_not_hide_the_status_bar()
    {
        var plist = RepoFiles.ReadText(AppDir + "/Platforms/iOS/Info.plist");
        Assert.DoesNotContain("UIStatusBarHidden", plist, StringComparison.Ordinal);
        foreach (var file in FilesUnder(AppDir + "/Platforms/iOS", ".cs"))
        {
            Assert.DoesNotContain("PrefersStatusBarHidden", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }
}
