using System.Globalization;

namespace UnDeta.Core.Theme;

/// <summary>WCAG 2.x のコントラスト比（相対輝度）。配色が読めることをテストで確かめるために使う。</summary>
public static class ColorContrast
{
    /// <summary>2色（#RRGGBB）のコントラスト比（1〜21）。順序は問わない。</summary>
    /// <exception cref="FormatException">#RRGGBB の形でないとき。</exception>
    public static double Ratio(string a, string b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        var (hi, lo) = la >= lb ? (la, lb) : (lb, la);
        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>相対輝度（0〜1）。</summary>
    /// <exception cref="FormatException">#RRGGBB の形でないとき。</exception>
    public static double Luminance(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        if (hex.Length != 7 || hex[0] != '#')
        {
            throw new FormatException("Color must be #RRGGBB.");
        }

        return (0.2126 * Channel(hex, 1)) + (0.7152 * Channel(hex, 3)) + (0.0722 * Channel(hex, 5));
    }

    private static double Channel(string hex, int start)
    {
        if (!int.TryParse(hex.AsSpan(start, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException("Color must be #RRGGBB.");
        }

        var c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
