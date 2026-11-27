using System.Buffers.Binary;

namespace UnDeta.Core.Tests.Resources;

/// <summary>
/// 端末の言語を英語・日本語に切り替えて撮ったスクリーンショットがそろっていることの検査
/// （PLAN「英語・日本語それぞれでスクリーンショットを撮って確認」）。
/// 名前は <c>docs/screenshots/l10n-device-{言語}-{画面}-{OS}.png</c>。
/// 中身の目視確認の結果は PROGRESS.md に書く。ここではファイルがあり、縦長の PNG として読めることだけを確かめる。
/// </summary>
public sealed class LocalizationScreenshotTests
{
    private const string Dir = "docs/screenshots";

    private static readonly string[] Languages = ["en", "ja"];

    // Android はエミュレータで全画面を操作して撮る。ランチャーはアプリ名（Un-deta / うん、出た。）の確認
    private static readonly string[] AndroidScreens =
        ["launcher", "home", "calendar", "heatmap", "backup", "about", "terms"];

    // iOS シミュレータは操作（スワイプ・タップ）できないことがあるため、起動直後に見える範囲（アプリのホーム）。
    // ホーム画面のアプリ名は前のタスクで端末の言語を切り替えて撮った appname-en-ios.png / appname-ja-ios.png で確認済み
    private static readonly string[] IosScreens = ["home"];

    public static TheoryData<string> ExpectedFiles()
    {
        var data = new TheoryData<string>();
        foreach (var lang in Languages)
        {
            foreach (var screen in AndroidScreens)
            {
                data.Add($"l10n-device-{lang}-{screen}-android.png");
            }

            foreach (var screen in IosScreens)
            {
                data.Add($"l10n-device-{lang}-{screen}-ios.png");
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ExpectedFiles))]
    public void Screenshot_exists_for_each_language_and_screen(string fileName)
    {
        var path = RepoFiles.PathOf($"{Dir}/{fileName}");

        Assert.True(File.Exists(path), $"{fileName} がありません");
    }

    [Theory]
    [MemberData(nameof(ExpectedFiles))]
    public void Screenshot_is_portrait_png(string fileName)
    {
        var path = RepoFiles.PathOf($"{Dir}/{fileName}");
        Assert.True(File.Exists(path), $"{fileName} がありません");

        var bytes = File.ReadAllBytes(path);
        byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        Assert.True(bytes.Length > 33, "PNG として短すぎます");
        Assert.Equal(signature, bytes[..8]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(bytes, 12, 4));

        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        Assert.True(width >= 300, $"幅が小さすぎます: {width}");
        Assert.True(height > width, $"縦長ではありません: {width}x{height}");
    }

    [Fact]
    public void Each_screen_has_both_languages_with_distinct_images()
    {
        foreach (var (platform, screens) in new[] { ("android", AndroidScreens), ("ios", IosScreens) })
        {
            foreach (var screen in screens)
            {
                var en = RepoFiles.PathOf($"{Dir}/l10n-device-en-{screen}-{platform}.png");
                var ja = RepoFiles.PathOf($"{Dir}/l10n-device-ja-{screen}-{platform}.png");
                Assert.True(File.Exists(en) && File.Exists(ja), $"{screen}-{platform} の英語・日本語がそろっていません");
                Assert.NotEqual(File.ReadAllBytes(en), File.ReadAllBytes(ja));
            }
        }
    }
}
