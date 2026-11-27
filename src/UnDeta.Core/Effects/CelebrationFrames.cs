namespace UnDeta.Core.Effects;

/// <summary>「すっきり！」の文字のある時点の見た目（中心からのずれは画面側で付ける）。</summary>
/// <param name="Opacity">不透明度（0〜1）。</param>
/// <param name="OffsetY">基準位置からの縦のずれ（下が正、DIP）。</param>
/// <param name="Scale">拡大率。</param>
public sealed record CelebrationFrame(double Opacity, double OffsetY, double Scale);

/// <summary>粒のある時点の見た目。</summary>
/// <param name="Opacity">不透明度（0〜1）。</param>
/// <param name="X">中心からの横のずれ（DIP）。</param>
/// <param name="Y">中心からの縦のずれ（下が正、DIP）。</param>
/// <param name="Scale">拡大率。</param>
public sealed record SparkleFrame(double Opacity, double X, double Y, double Scale);

/// <summary>粒の色。</summary>
public enum SparkleColor
{
    /// <summary>強調色（配色のライト／ダークに従う）</summary>
    Accent,

    /// <summary>金色（固定）</summary>
    Gold,

    /// <summary>緑（固定）</summary>
    Green,
}

/// <summary>粒の飛ぶ先（文字の中心から、DIP）と色。</summary>
public sealed record CelebrationSparkle(double Dx, double Dy, SparkleColor Color);
