using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Effects;

/// <summary>
/// 押下時の演出（SPEC「機能」1: 「すっきり！」／「ちょっとすっきり」）。
/// PWA 版 styles.css の celebration-pop（文字が弾んで出て、上に消える 1.4s）と
/// sparkle-burst（粒が外へ飛び散る 0.9s）を、経過時間からの見た目として計算する。画面はこれを毎フレーム当てるだけ。
/// 「ちょっと出た」は粒を少なめに、OS のモーション軽減が有効なら粒も動きもなしで文字だけを同じ時間出す。
/// 長さの単位は DIP（CSS の 1rem = 16）。
/// </summary>
public sealed class CelebrationEffect
{
    /// <summary>粒の大きさ（0.6rem）。</summary>
    public const double SparkleSize = 9.6;

    /// <summary>文字の位置（記録の欄の上端から 2.5rem）。</summary>
    public const double TopOffset = 40;

    private const string GoldHex = "#D9A441";
    private const string GreenHex = "#6AA56F";

    /// <summary>「ちょっと出た」で出す粒の数（PWA 版の .is-quiet）。</summary>
    private const int QuietSparkleCount = 3;

    // celebration-pop のキーフレーム（進み具合, 値）。プロパティごとに指定のあるキーフレームだけを結ぶ
    private static readonly (double At, double Value)[] OpacityKeys = [(0, 0), (0.2, 1), (0.8, 1), (1, 0)];
    private static readonly (double At, double Value)[] OffsetKeys = [(0, 12), (0.2, 0), (0.35, 0), (1, -16)];
    private static readonly (double At, double Value)[] ScaleKeys = [(0, 0.6), (0.2, 1.1), (0.35, 1), (1, 1)];

    private CelebrationEffect(CelebrationKind kind, string text, bool isAnimated, IReadOnlyList<CelebrationSparkle> sparkles)
    {
        Kind = kind;
        Text = text;
        IsAnimated = isAnimated;
        Sparkles = sparkles;
    }

    /// <summary>粒の全部（PWA 版の .sparkle の2〜7番目と同じ順）。</summary>
    public static IReadOnlyList<CelebrationSparkle> AllSparkles { get; } = Array.AsReadOnly(
    [
        new CelebrationSparkle(-72, -32, SparkleColor.Accent),
        new CelebrationSparkle(72, -32, SparkleColor.Gold),
        new CelebrationSparkle(-48, 40, SparkleColor.Green),
        new CelebrationSparkle(48, 40, SparkleColor.Accent),
        new CelebrationSparkle(0, -56, SparkleColor.Green),
        new CelebrationSparkle(0, 56, SparkleColor.Gold),
    ]);

    /// <summary>粒の動きの長さ。</summary>
    public static TimeSpan SparkleDuration { get; } = TimeSpan.FromMilliseconds(900);

    /// <summary>どちらのボタンの演出か。</summary>
    public CelebrationKind Kind { get; }

    /// <summary>出す文字（「すっきり！」など）。</summary>
    public string Text { get; }

    /// <summary>動かすか（モーション軽減なら false）。</summary>
    public bool IsAnimated { get; }

    /// <summary>出す粒（モーション軽減なら空）。</summary>
    public IReadOnlyList<CelebrationSparkle> Sparkles { get; }

    /// <summary>文字を出しておく時間（モーション軽減でも同じ）。</summary>
    public TimeSpan Duration { get; } = TimeSpan.FromMilliseconds(1400);

    public static CelebrationEffect Create(Celebration celebration, string text)
    {
        ArgumentNullException.ThrowIfNull(celebration);
        ArgumentNullException.ThrowIfNull(text);

        if (celebration.Style == CelebrationStyle.Reduced)
        {
            return new CelebrationEffect(celebration.Kind, text, isAnimated: false, Array.Empty<CelebrationSparkle>());
        }

        var sparkles = celebration.Kind == CelebrationKind.Little
            ? Array.AsReadOnly(AllSparkles.Take(QuietSparkleCount).ToArray())
            : AllSparkles;
        return new CelebrationEffect(celebration.Kind, text, isAnimated: true, sparkles);
    }

    /// <summary>固定色の粒の色（#RRGGBB）。強調色は配色に従うので null。</summary>
    public static string? HexOf(SparkleColor color) => color switch
    {
        SparkleColor.Gold => GoldHex,
        SparkleColor.Green => GreenHex,
        _ => null,
    };

    /// <summary>文字を出している間か。</summary>
    public bool IsVisibleAt(TimeSpan elapsed) => elapsed < Duration;

    /// <summary>経過時間での文字の見た目。</summary>
    public CelebrationFrame PopAt(TimeSpan elapsed)
    {
        if (!IsAnimated)
        {
            return new CelebrationFrame(IsVisibleAt(elapsed) ? 1 : 0, 0, 1);
        }

        var t = Progress(elapsed, Duration);
        return new CelebrationFrame(Sample(OpacityKeys, t), Sample(OffsetKeys, t), Sample(ScaleKeys, t));
    }

    /// <summary>経過時間での粒の見た目（中心から飛ぶ先へ、薄くなりながら大きくなる）。</summary>
    public SparkleFrame SparkleAt(CelebrationSparkle sparkle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(sparkle);

        var p = EaseOut(Progress(elapsed, SparkleDuration));
        return new SparkleFrame(Lerp(1, 0, p), Lerp(0, sparkle.Dx, p), Lerp(0, sparkle.Dy, p), Lerp(0.4, 1, p));
    }

    /// <summary>CSS の ease-out（cubic-bezier(0, 0, 0.58, 1)）。範囲外は 0〜1 に丸める。</summary>
    public static double EaseOut(double x)
    {
        if (!(x > 0))
        {
            return 0;
        }
        if (x >= 1)
        {
            return 1;
        }

        // x(s) = 3(1-s)s²·0.58 + s³ は単調増加なので二分法で s を求め、y(s) = 3(1-s)s² + s³
        double lo = 0, hi = 1;
        for (var i = 0; i < 60; i++)
        {
            var mid = (lo + hi) / 2;
            if (BezierX(mid) < x)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        var s = (lo + hi) / 2;
        return (3 * (1 - s) * s * s) + (s * s * s);
    }

    private static double BezierX(double s) => (3 * (1 - s) * s * s * 0.58) + (s * s * s);

    private static double Progress(TimeSpan elapsed, TimeSpan duration) =>
        Math.Clamp(elapsed.TotalMilliseconds / duration.TotalMilliseconds, 0, 1);

    private static double Sample((double At, double Value)[] keys, double t)
    {
        for (var i = 1; i < keys.Length; i++)
        {
            if (t <= keys[i].At)
            {
                var (fromAt, from) = keys[i - 1];
                var (toAt, to) = keys[i];
                return Lerp(from, to, EaseOut((t - fromAt) / (toAt - fromAt)));
            }
        }
        return keys[^1].Value;
    }

    private static double Lerp(double from, double to, double p) => p >= 1 ? to : from + ((to - from) * p);
}
