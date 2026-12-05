using System.Buffers.Binary;

namespace UnDeta.Core.Tests.Store;

/// <summary>
/// ストアに載せる画像（docs/store/screenshots・docs/store/graphics）と公開手順書（docs/store/publishing-guide.md）。
/// 画像はストアが受け付ける大きさであること、手順書には人間が行う作業の見出しがそろっていることを確かめる。
/// </summary>
public sealed class StoreAssetsTests
{
    private const string GuidePath = "docs/store/publishing-guide.md";

    /// <summary>PNG の幅と高さ（IHDR）。</summary>
    private static (int Width, int Height) PngSize(string path)
    {
        var bytes = File.ReadAllBytes(RepoFiles.PathOf(path));
        Assert.True(bytes.Length > 24, $"{path} が PNG ではありません");
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, bytes[..4]);
        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
    }

    private static string[] Pngs(string dir) =>
        Directory.GetFiles(RepoFiles.PathOf(dir), "*.png").Select(p => Path.Combine(dir, Path.GetFileName(p))).OrderBy(p => p, StringComparer.Ordinal).ToArray();

    [Theory]
    [InlineData("docs/store/screenshots/ios-6.9-ja", 1320, 2868, 1)] // App Store: iPhone 6.9 インチ（縦）
    [InlineData("docs/store/screenshots/ipad-13-ja", 2064, 2752, 3)] // App Store: iPad 13 インチ（縦）。iPad に対応しているので必須
    [InlineData("docs/store/screenshots/ios-6.9-en", 1320, 2868, 1)]
    [InlineData("docs/store/screenshots/ipad-13-en", 2064, 2752, 3)]
    [InlineData("docs/store/screenshots/ios-6.3-ja", 1206, 2622, 1)] // App Store: iPhone 6.1/6.3 インチ（縦）。App Store Connect で必須になった大きさ
    [InlineData("docs/store/screenshots/ios-6.3-en", 1206, 2622, 1)]
    [InlineData("docs/store/screenshots/iphone-duo-outer-ja", 1398, 2034, 1)] // App Store: iPhone Duo（閉じた外側の画面・縦）
    [InlineData("docs/store/screenshots/iphone-duo-outer-en", 1398, 2034, 1)]
    [InlineData("docs/store/screenshots/iphone-duo-inner-ja", 2853, 2007, 1)] // App Store: iPhone Duo（開いた内側の画面・横）
    [InlineData("docs/store/screenshots/iphone-duo-inner-en", 2853, 2007, 1)]
    public void AppStoreのスクリーンショットは受け付ける大きさ(string dir, int width, int height, int min)
    {
        var files = Pngs(dir);
        Assert.True(files.Length >= min && files.Length <= 10, $"{dir} は {min}〜10 枚（{files.Length} 枚）");
        foreach (var f in files)
        {
            Assert.Equal((width, height), PngSize(f));
        }
    }

    [Theory]
    [InlineData("docs/store/screenshots/android-phone-ja")]
    [InlineData("docs/store/screenshots/android-phone-en")]
    public void GooglePlayのスクリーンショットは受け付ける大きさ(string dir)
    {
        // スマホ: 2〜8 枚、各辺 320〜3840px、長い辺は短い辺の2倍まで
        var files = Pngs(dir);
        Assert.InRange(files.Length, 2, 8);
        foreach (var f in files)
        {
            var (w, h) = PngSize(f);
            Assert.InRange(w, 320, 3840);
            Assert.InRange(h, 320, 3840);
            Assert.True(Math.Max(w, h) <= 2 * Math.Min(w, h), $"{f} の縦横比が 1:2 を超えています");
        }
    }

    [Theory]
    [InlineData("docs/store/graphics/play-icon-512.png", 512, 512)]
    [InlineData("docs/store/graphics/play-feature-graphic-ja.png", 1024, 500)]
    [InlineData("docs/store/graphics/play-feature-graphic-en.png", 1024, 500)]
    public void GooglePlayのアイコンとフィーチャーグラフィックの大きさ(string path, int width, int height)
    {
        Assert.Equal((width, height), PngSize(path));
    }

    [Theory]
    [InlineData("docs/store/graphics/app-store-header.png", 3840, 1646)] // プロダクトページのヘッダー（21:9）
    [InlineData("docs/store/graphics/app-store-search-results.png", 3840, 2560)] // 検索結果（3:2）
    public void AppStoreのクリエイティブアセットは受け付ける大きさで透過なし(string path, int width, int height)
    {
        Assert.Equal((width, height), PngSize(path));
        // IHDR のカラータイプ: 2 = RGB（アルファなし）。App Store はアルファチャンネルのある画像を受け付けない
        var bytes = File.ReadAllBytes(RepoFiles.PathOf(path));
        Assert.Equal(2, bytes[25]);
    }

    [Theory]
    [InlineData("## 1. アカウントの準備")]
    [InlineData("## 2. 公開ページ（プライバシーポリシー・サポート）")]
    [InlineData("## 3. アプリ ID とバージョン")]
    [InlineData("## 4. Android（Google Play）")]
    [InlineData("## 5. iOS（App Store）")]
    [InlineData("## 6. 審査に出す前の確認")]
    [InlineData("## 7. 用意済みのもの")]
    public void 公開手順書に必要な見出しがある(string heading)
    {
        var text = RepoFiles.ReadText(GuidePath);
        Assert.Contains(heading + "\n", text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void 公開手順書は用意した画像をすべて案内している()
    {
        var text = RepoFiles.ReadText(GuidePath);
        foreach (var dir in new[] { "docs/store/screenshots/ios-6.9-ja", "docs/store/screenshots/ipad-13-ja", "docs/store/screenshots/android-phone-ja", "docs/store/screenshots/ios-6.9-en", "docs/store/screenshots/ipad-13-en", "docs/store/screenshots/ios-6.3-ja", "docs/store/screenshots/ios-6.3-en", "docs/store/screenshots/android-phone-en", "docs/store/screenshots/iphone-duo-outer-ja", "docs/store/screenshots/iphone-duo-outer-en", "docs/store/screenshots/iphone-duo-inner-ja", "docs/store/screenshots/iphone-duo-inner-en", "docs/store/graphics/app-store-header.png", "docs/store/graphics/app-store-search-results.png", "docs/store/graphics" })
        {
            Assert.Contains(dir, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void 公開手順書の署名の手順は鍵をリポジトリに置かない()
    {
        // アップロード鍵・パスワードはリポジトリの外に置き、コミットしないことを書いておく。
        // パスワードはコマンドに直接書かず、環境変数（env:）から渡す
        var text = RepoFiles.ReadText(GuidePath);
        Assert.Contains("リポジトリの外", text, StringComparison.Ordinal);
        foreach (var key in new[] { "AndroidSigningKeyPass=", "AndroidSigningStorePass=" })
        {
            Assert.Contains(key, text, StringComparison.Ordinal);
            var at = 0;
            while ((at = text.IndexOf(key, at, StringComparison.Ordinal)) >= 0)
            {
                at += key.Length;
                Assert.StartsWith("env:", text[at..], StringComparison.Ordinal);
            }
        }
    }
}
