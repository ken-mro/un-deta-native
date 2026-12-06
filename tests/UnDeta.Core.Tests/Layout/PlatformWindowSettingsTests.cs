using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 折りたたみ端末・大画面・回転のためのプラットフォーム設定（SPEC「折りたたみ端末・大画面・回転」）。
/// Android: ConfigurationChanges・ResizeableActivity を false にしない・向きを固定しない。
/// iOS: UIRequiresFullScreen を使わない（iPad のマルチタスク・iPhone Duo）・iPhone は縦横、iPad は4方向。
/// App（MAUI）は Core のテストから参照できないので、設定ファイルと C# をファイルとして読んで確かめる。
/// </summary>
public sealed partial class PlatformWindowSettingsTests
{
    private const string AndroidDir = "src/UnDeta.App/Platforms/Android";
    private const string ActivityCode = AndroidDir + "/MainActivity.cs";
    private const string ManifestPath = AndroidDir + "/AndroidManifest.xml";
    private const string AppDir = "src/UnDeta.App";
    private const string ProjectPath = AppDir + "/UnDeta.App.csproj";
    private const string PlistPath = AppDir + "/Platforms/iOS/Info.plist";

    private static readonly XNamespace AndroidNs = "http://schemas.android.com/apk/res/android";

    [GeneratedRegex(@"ConfigurationChanges\s*=\s*([^,\]\)]+)")]
    private static partial Regex ConfigurationChanges();

    private static IEnumerable<string> FilesUnder(string relativeDir, params string[] extensions) =>
        Directory.EnumerateFiles(RepoFiles.PathOf(relativeDir), "*", SearchOption.AllDirectories)
            .Where(p => extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static XElement PlistDict() => XDocument.Parse(RepoFiles.ReadText(PlistPath)).Root!.Element("dict")!;

    private static XElement? ValueOf(XElement dict, string key) =>
        dict.Elements("key").FirstOrDefault(k => k.Value == key)?.ElementsAfterSelf().FirstOrDefault();

    private static string[] StringArray(string key)
    {
        var value = ValueOf(PlistDict(), key);
        Assert.NotNull(value);
        Assert.Equal("array", value!.Name.LocalName);
        return value.Elements().Select(e => e.Value.Trim()).ToArray();
    }

    // ---- Android ----

    [Theory]
    [InlineData("ScreenSize")]
    [InlineData("SmallestScreenSize")]
    [InlineData("ScreenLayout")]
    [InlineData("Orientation")]
    [InlineData("UiMode")]
    [InlineData("Density")]
    public void Android_activity_handles_all_spec_configuration_changes(string change)
    {
        var match = ConfigurationChanges().Match(RepoFiles.ReadText(ActivityCode));

        Assert.True(match.Success, "MainActivity に ConfigurationChanges がありません");
        Assert.Contains($"ConfigChanges.{change}", match.Groups[1].Value.Split('|').Select(s => s.Trim()));
    }

    [Fact]
    public void Android_never_disables_resizeable_activity()
    {
        // 分割表示・フリーフォーム・折りたたみの開閉でサイズを変えられるようにする（targetSdk 24 以降の既定は true）
        foreach (var file in FilesUnder(AndroidDir, ".cs", ".xml"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotMatch(new Regex(@"ResizeableActivity\s*=\s*false", RegexOptions.IgnoreCase), text);
            Assert.DoesNotMatch(new Regex(@"resizeableActivity\s*=\s*""false""", RegexOptions.IgnoreCase), text);
        }

        var application = XDocument.Parse(RepoFiles.ReadText(ManifestPath)).Root!.Element("application")!;
        Assert.NotEqual("false", application.Attribute(AndroidNs + "resizeableActivity")?.Value);
    }

    [Fact]
    public void Android_does_not_lock_orientation_or_aspect_ratio()
    {
        // 向き・縦横比を固定すると、大画面や開いた折りたたみ端末で黒帯（レターボックス）になる
        var forbidden = new Regex(
            @"ScreenOrientation\s*=|screenOrientation\s*=|RequestedOrientation\s*=|maxAspectRatio|minAspectRatio|MaxAspectRatio|MinAspectRatio");

        foreach (var file in FilesUnder(AppDir, ".cs", ".xml"))
        {
            Assert.DoesNotMatch(forbidden, File.ReadAllText(file));
        }
    }

    // ---- iOS ----

    [Fact]
    public void Ios_build_accepts_a_newer_xcode_for_the_iphone_duo()
    {
        // iOS 27.0 の SDK でビルドしたアプリは、iPhone Duo では右のステータスバーの帯を除いた枠に縮められる（全幅にならない）。
        // 27.1 以降の Xcode でビルドするため、.NET for iOS（27.0）の Xcode の版の検査を iOS だけ外す
        var project = XDocument.Parse(RepoFiles.ReadText(ProjectPath)).Root!;
        var setting = project.Elements("PropertyGroup")
            .Where(g => (g.Attribute("Condition")?.Value ?? "").Contains("'ios'", StringComparison.Ordinal))
            .SelectMany(g => g.Elements("ValidateXcodeVersion"))
            .SingleOrDefault();

        Assert.NotNull(setting);
        Assert.Equal("false", setting!.Value.Trim());
    }

    [Fact]
    public void Ios_does_not_require_full_screen()
    {
        // UIRequiresFullScreen を付けると iPad の Split View / Slide Over / Stage Manager に参加できず、
        // iPhone Duo の内画面では引き伸ばし・黒帯表示になる
        Assert.Null(ValueOf(PlistDict(), "UIRequiresFullScreen"));
        Assert.DoesNotContain("UIRequiresFullScreen", RepoFiles.ReadText(ProjectPath), StringComparison.Ordinal);
        foreach (var file in FilesUnder(AppDir + "/Platforms/iOS", ".plist", ".cs"))
        {
            Assert.DoesNotContain("UIRequiresFullScreen", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Ios_iphone_supports_portrait_and_both_landscapes()
    {
        var orientations = StringArray("UISupportedInterfaceOrientations");

        Assert.Contains("UIInterfaceOrientationPortrait", orientations);
        Assert.Contains("UIInterfaceOrientationLandscapeLeft", orientations);
        Assert.Contains("UIInterfaceOrientationLandscapeRight", orientations);
    }

    [Fact]
    public void Ios_ipad_supports_all_four_orientations()
    {
        // iPad のマルチタスク（Split View など）には4方向すべてが必要
        var orientations = StringArray("UISupportedInterfaceOrientations~ipad");

        Assert.Equal(
            new[]
            {
                "UIInterfaceOrientationLandscapeLeft",
                "UIInterfaceOrientationLandscapeRight",
                "UIInterfaceOrientationPortrait",
                "UIInterfaceOrientationPortraitUpsideDown",
            },
            orientations.Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Ios_runs_natively_on_iphone_and_ipad()
    {
        // iPad（2）を含めないと iPad では iPhone 用の拡大表示になり、分割表示に対応できない
        Assert.Equal(["1", "2"], StringArray("UIDeviceFamily").Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Ios_has_launch_storyboard_for_multitasking()
    {
        // iPad のマルチタスクには起動画面のストーリーボードが必要。MAUI は MauiSplashScreen から
        // MauiSplash.storyboard を作り UILaunchStoryboardName を設定するので、それを上書き・削除しない
        Assert.Contains("<MauiSplashScreen ", RepoFiles.ReadText(ProjectPath), StringComparison.Ordinal);
        Assert.Null(ValueOf(PlistDict(), "UILaunchStoryboardName"));
        Assert.Null(ValueOf(PlistDict(), "UILaunchImages"));
    }

    [Fact]
    public void Ios_code_does_not_restrict_orientations_at_runtime()
    {
        // Info.plist で許可した向きを、コードで狭めない
        var forbidden = new Regex(@"GetSupportedInterfaceOrientations|SupportedInterfaceOrientations\s*(=>|\{|=)|RequestGeometryUpdate");

        foreach (var file in FilesUnder(AppDir, ".cs"))
        {
            Assert.DoesNotMatch(forbidden, File.ReadAllText(file));
        }
    }
}
