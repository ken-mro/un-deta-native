using System.Globalization;
using System.Text.RegularExpressions;
using UnDeta.Core.Effects;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.Effects;

/// <summary>
/// 押下時の演出（SPEC「機能」1: 「すっきり！」／「ちょっとすっきり」、OS のモーション軽減では控えめに）。
/// 動きは PWA 版 styles.css の celebration-pop（1.4s）と sparkle-burst（0.9s）を写す。
/// </summary>
public sealed class CelebrationEffectTests
{
    private static readonly Celebration DoneNormal = new(CelebrationKind.Done, CelebrationStyle.Normal);
    private static readonly Celebration LittleNormal = new(CelebrationKind.Little, CelebrationStyle.Normal);
    private static readonly Celebration DoneReduced = new(CelebrationKind.Done, CelebrationStyle.Reduced);
    private static readonly Celebration LittleReduced = new(CelebrationKind.Little, CelebrationStyle.Reduced);

    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    private static void Near(double expected, double actual, double tolerance = 0.005) =>
        Assert.InRange(actual, expected - tolerance, expected + tolerance);

    [Fact]
    public void Create_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => CelebrationEffect.Create(null!, "text"));
        Assert.Throws<ArgumentNullException>(() => CelebrationEffect.Create(DoneNormal, null!));
    }

    [Fact]
    public void Keeps_text_and_kind()
    {
        var effect = CelebrationEffect.Create(LittleNormal, "a-little");

        Assert.Equal("a-little", effect.Text);
        Assert.Equal(CelebrationKind.Little, effect.Kind);
    }

    [Fact]
    public void Done_shows_all_six_sparkles()
    {
        var effect = CelebrationEffect.Create(DoneNormal, "t");

        Assert.True(effect.IsAnimated);
        Assert.Equal(CelebrationEffect.AllSparkles, effect.Sparkles);
        Assert.Equal(6, effect.Sparkles.Count);
    }

    [Fact]
    public void Little_shows_fewer_sparkles()
    {
        // PWA 版の .celebration.is-quiet: 粒を少なめに（最初の3つだけ）
        var effect = CelebrationEffect.Create(LittleNormal, "t");

        Assert.True(effect.IsAnimated);
        Assert.Equal(CelebrationEffect.AllSparkles.Take(3), effect.Sparkles);
    }

    [Theory]
    [MemberData(nameof(ReducedCelebrations))]
    public void Reduced_motion_has_no_sparkles_and_no_movement(Celebration celebration)
    {
        var effect = CelebrationEffect.Create(celebration, "t");

        Assert.False(effect.IsAnimated);
        Assert.Empty(effect.Sparkles);
        foreach (var ms in new[] { 0d, 100, 280, 700, 1399 })
        {
            Assert.Equal(new CelebrationFrame(1, 0, 1), effect.PopAt(Ms(ms)));
        }
    }

    public static TheoryData<Celebration> ReducedCelebrations => new() { DoneReduced, LittleReduced };

    [Fact]
    public void Duration_is_same_for_every_style()
    {
        Assert.Equal(Ms(1400), CelebrationEffect.Create(DoneNormal, "t").Duration);
        Assert.Equal(Ms(1400), CelebrationEffect.Create(DoneReduced, "t").Duration);
        Assert.Equal(Ms(900), CelebrationEffect.SparkleDuration);
    }

    [Fact]
    public void Text_disappears_after_duration()
    {
        Assert.Equal(0, CelebrationEffect.Create(DoneNormal, "t").PopAt(Ms(1400)).Opacity);
        Assert.Equal(0, CelebrationEffect.Create(DoneReduced, "t").PopAt(Ms(1400)).Opacity);
        Assert.Equal(0, CelebrationEffect.Create(DoneReduced, "t").PopAt(Ms(5000)).Opacity);
        Assert.False(CelebrationEffect.Create(DoneReduced, "t").IsVisibleAt(Ms(1400)));
        Assert.True(CelebrationEffect.Create(DoneReduced, "t").IsVisibleAt(Ms(1399)));
        Assert.True(CelebrationEffect.Create(DoneNormal, "t").IsVisibleAt(Ms(0)));
    }

    [Fact]
    public void Pop_follows_keyframes()
    {
        var effect = CelebrationEffect.Create(DoneNormal, "t");

        // 0%: 透明・0.75rem 下・0.6 倍
        Assert.Equal(new CelebrationFrame(0, 12, 0.6), effect.PopAt(TimeSpan.Zero));
        // 20%: 不透明・1.1 倍
        var f20 = effect.PopAt(Ms(280));
        Near(1, f20.Opacity);
        Near(0, f20.OffsetY);
        Near(1.1, f20.Scale);
        // 35%: 1 倍
        var f35 = effect.PopAt(Ms(490));
        Near(1, f35.Scale);
        Near(0, f35.OffsetY);
        // 80%: まだ不透明
        Near(1, effect.PopAt(Ms(1120)).Opacity);
        // 100%: 透明・1rem 上
        var end = effect.PopAt(Ms(1400));
        Assert.Equal(new CelebrationFrame(0, -16, 1), end);
        // 終わったあと・始まる前は端の値（animation-fill-mode: both）
        Assert.Equal(end, effect.PopAt(Ms(3000)));
        Assert.Equal(effect.PopAt(TimeSpan.Zero), effect.PopAt(Ms(-10)));
    }

    [Fact]
    public void Pop_eases_out_between_keyframes()
    {
        var effect = CelebrationEffect.Create(DoneNormal, "t");

        // 0%〜20% の中間（10%）: ease-out(0.5) ≈ 0.684
        var e = CelebrationEffect.EaseOut(0.5);
        var f = effect.PopAt(Ms(140));
        Near(0.684, f.Opacity);
        Near(0.6 + (0.5 * e), f.Scale, 1e-9);
        Near(12 * (1 - e), f.OffsetY, 1e-9);
        // 35%〜100% の中間で、opacity は 80% までは 1
        Near(1, effect.PopAt(Ms(900)).Opacity);
        Assert.InRange(effect.PopAt(Ms(900)).OffsetY, -16, 0);
    }

    [Fact]
    public void Sparkle_bursts_outward_and_fades()
    {
        var effect = CelebrationEffect.Create(DoneNormal, "t");
        var s = CelebrationEffect.AllSparkles[1]; // 右上

        Assert.Equal(new SparkleFrame(1, 0, 0, 0.4), effect.SparkleAt(s, TimeSpan.Zero));
        var mid = effect.SparkleAt(s, Ms(450));
        Near(1 - 0.684, mid.Opacity);
        Near(s.Dx * 0.684, mid.X, 0.1);
        Near(s.Dy * 0.684, mid.Y, 0.1);
        Near(0.4 + (0.6 * 0.684), mid.Scale);
        Assert.Equal(new SparkleFrame(0, s.Dx, s.Dy, 1), effect.SparkleAt(s, Ms(900)));
        Assert.Equal(new SparkleFrame(0, s.Dx, s.Dy, 1), effect.SparkleAt(s, Ms(1400)));
    }

    [Fact]
    public void Sparkle_RejectsNull()
    {
        var effect = CelebrationEffect.Create(DoneNormal, "t");
        Assert.Throws<ArgumentNullException>(() => effect.SparkleAt(null!, TimeSpan.Zero));
    }

    [Fact]
    public void EaseOut_matches_css_ease_out()
    {
        Assert.Equal(0, CelebrationEffect.EaseOut(0));
        Assert.Equal(1, CelebrationEffect.EaseOut(1));
        Near(0.684, CelebrationEffect.EaseOut(0.5));
        Assert.Equal(0, CelebrationEffect.EaseOut(-1));
        Assert.Equal(1, CelebrationEffect.EaseOut(2));
        var previous = 0d;
        for (var i = 1; i <= 20; i++)
        {
            var x = i / 20d;
            var y = CelebrationEffect.EaseOut(x);
            Assert.True(y >= previous, "単調増加");
            Assert.True(y >= x - 1e-9, "ease-out は直線より先に進む");
            previous = y;
        }
    }

    [Fact]
    public void Fixed_sparkle_colors_are_hex()
    {
        Assert.Equal("#D9A441", CelebrationEffect.HexOf(SparkleColor.Gold));
        Assert.Equal("#6AA56F", CelebrationEffect.HexOf(SparkleColor.Green));
        // Accent は配色（ライト／ダーク）に従うので固定の値を持たない
        Assert.Null(CelebrationEffect.HexOf(SparkleColor.Accent));
    }

    [Fact]
    public void Sparkles_match_pwa_styles()
    {
        var css = RepoFiles.ReadText("reference/pwa/styles.css");
        var rules = Regex.Matches(
            css,
            @"\.sparkle:nth-of-type\((\d+)\)\s*\{\s*--dx:\s*(-?[\d.]+)(?:rem)?;\s*--dy:\s*(-?[\d.]+)(?:rem)?;(?:\s*background:\s*(#[0-9a-fA-F]{6});)?\s*\}");

        Assert.Equal(6, rules.Count);
        for (var i = 0; i < rules.Count; i++)
        {
            var m = rules[i];
            // nth-of-type は文字の span を含めて数えるので、粒は 2 番目から
            Assert.Equal(i + 2, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            var expected = new CelebrationSparkle(
                double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * 16,
                double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) * 16,
                m.Groups[4].Success
                    ? (string.Equals(m.Groups[4].Value, "#d9a441", StringComparison.OrdinalIgnoreCase) ? SparkleColor.Gold : SparkleColor.Green)
                    : SparkleColor.Accent);
            Assert.Equal(expected, CelebrationEffect.AllSparkles[i]);
            if (m.Groups[4].Success)
            {
                Assert.Equal(m.Groups[4].Value, CelebrationEffect.HexOf(expected.Color), StringComparer.OrdinalIgnoreCase);
            }
        }

        // 「ちょっと出た」は nth-of-type(n + 5) 以降を隠す → 2〜4 番目の3つ
        Assert.Contains(".celebration.is-quiet .sparkle:nth-of-type(n + 5)", css, StringComparison.Ordinal);
        Assert.Contains("animation: celebration-pop 1.4s ease-out both", css, StringComparison.Ordinal);
        Assert.Contains("animation: sparkle-burst 0.9s ease-out both", css, StringComparison.Ordinal);
        Assert.Matches(@"\.sparkle\s*\{[^}]*width:\s*0\.6rem", css);
        Assert.Equal(9.6, CelebrationEffect.SparkleSize, 3);
        // 文字の位置（.celebration の top: 2.5rem）
        Assert.Matches(@"\.celebration\s*\{[^}]*top:\s*2\.5rem", css);
        Assert.Equal(40, CelebrationEffect.TopOffset);
    }
}
