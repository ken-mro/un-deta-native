using System.Buffers.Binary;

namespace UnDeta.Core.Tests.Layout;

/// <summary>
/// 端末・画面の大きさ・文字サイズの組み合わせで撮ったスクリーンショットがそろっていることの検査
/// （PLAN「スクリーンショットで確認: iPhone 縦・横、iPad（全画面・分割表示）、Android 折りたたみ（閉じた／開いた）、文字サイズ最大」）。
/// 名前は <c>docs/screenshots/matrix-{場面}-{OS}.png</c>。中身の目視確認の結果は PROGRESS.md に書く。
/// ここではファイルがあり、PNG として読め、向き（縦長／横長）が場面どおりであることだけを確かめる。
/// iPhone 横向き・iPad 分割表示はシミュレータをコマンドで操作できないため未撮影（HUMAN_TODO.md に記録）。
/// </summary>
public sealed class DeviceMatrixScreenshotTests
{
    private const string Dir = "docs/screenshots";

    public enum Orientation
    {
        Portrait,
        Landscape,
    }

    // Android の折りたたみは wm size / density で模擬（閉じた＝通常のスマホの縦、開いた＝ほぼ正方形の内画面を横長で）
    private static readonly (string File, Orientation Orientation)[] Cases =
    [
        ("matrix-fold-closed-android.png", Orientation.Portrait),
        ("matrix-fold-closed-bottom-android.png", Orientation.Portrait),
        ("matrix-fold-open-android.png", Orientation.Landscape),
        ("matrix-fold-open-bottom-android.png", Orientation.Landscape),
        ("matrix-fontmax-fold-closed-android.png", Orientation.Portrait),
        ("matrix-fontmax-fold-open-android.png", Orientation.Landscape),
        ("matrix-iphone-portrait-ios.png", Orientation.Portrait),
        ("matrix-ipad-full-ios.png", Orientation.Portrait),
        ("matrix-fontmax-iphone-ios.png", Orientation.Portrait),
        ("matrix-fontmax-ipad-ios.png", Orientation.Portrait),
    ];

    public static TheoryData<string, Orientation> ExpectedFiles()
    {
        var data = new TheoryData<string, Orientation>();
        foreach (var (file, orientation) in Cases)
        {
            data.Add(file, orientation);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ExpectedFiles))]
    public void Screenshot_exists_as_png_with_expected_orientation(string fileName, Orientation orientation)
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
        Assert.True(Math.Min(width, height) >= 300, $"小さすぎます: {width}x{height}");
        if (orientation == Orientation.Portrait)
        {
            Assert.True(height > width, $"縦長ではありません: {width}x{height}");
        }
        else
        {
            Assert.True(width > height, $"横長ではありません: {width}x{height}");
        }
    }

    [Fact]
    public void Font_max_screenshots_differ_from_default_size()
    {
        foreach (var (fontMax, normal) in new[]
                 {
                     ("matrix-fontmax-fold-closed-android.png", "matrix-fold-closed-android.png"),
                     ("matrix-fontmax-fold-open-android.png", "matrix-fold-open-android.png"),
                     ("matrix-fontmax-iphone-ios.png", "matrix-iphone-portrait-ios.png"),
                     ("matrix-fontmax-ipad-ios.png", "matrix-ipad-full-ios.png"),
                 })
        {
            var a = RepoFiles.PathOf($"{Dir}/{fontMax}");
            var b = RepoFiles.PathOf($"{Dir}/{normal}");
            Assert.True(File.Exists(a) && File.Exists(b), $"{fontMax} / {normal} がそろっていません");
            Assert.NotEqual(File.ReadAllBytes(a), File.ReadAllBytes(b));
        }
    }
}
