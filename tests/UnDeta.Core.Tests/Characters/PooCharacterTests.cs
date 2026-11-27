using System.Globalization;
using System.Xml.Linq;
using UnDeta.Core.Characters;

namespace UnDeta.Core.Tests.Characters;

/// <summary>
/// ホームのキャラクター（SPEC「機能」1: PWA 版の SVG を移植）。
/// 形は PWA 版 index.html の「出た」「ちょっと出た」ボタンの SVG と1対1で同じであることを固定する。
/// </summary>
public sealed class PooCharacterTests
{
    private const string PwaIndex = "reference/pwa/index.html";

    /// <summary>index.html から class="poo …" の svg を順に取り出す（1つ目＝出た、2つ目＝ちょっと出た）。</summary>
    private static List<XElement> PwaSvgs()
    {
        var html = RepoFiles.ReadText(PwaIndex);
        var result = new List<XElement>();
        var start = 0;
        while ((start = html.IndexOf("<svg class=\"poo", start, StringComparison.Ordinal)) >= 0)
        {
            var end = html.IndexOf("</svg>", start, StringComparison.Ordinal) + "</svg>".Length;
            result.Add(XElement.Parse(html[start..end]));
            start = end;
        }
        return result;
    }

    private static double Num(XElement e, string name) =>
        double.Parse((string)e.Attribute(name)!, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static XElement Group(XElement svg, string cls) =>
        svg.Elements("g").Single(g => (string?)g.Attribute("class") == cls);

    private static CharacterShape ShapeOf(XElement e) => e.Name.LocalName switch
    {
        "rect" => new CharacterRoundRect(Num(e, "x"), Num(e, "y"), Num(e, "width"), Num(e, "height"), Num(e, "rx")),
        "circle" => new CharacterCircle(Num(e, "cx"), Num(e, "cy"), Num(e, "r")),
        "path" => new CharacterPath((string)e.Attribute("d")!, (string?)e.Attribute("fill") == "none"),
        var other => throw new InvalidOperationException(other),
    };

    private static List<CharacterShape> ShapesOf(XElement svg, string cls) =>
        Group(svg, cls).Elements().Select(ShapeOf).ToList();

    private static CharacterViewBox ViewBoxOf(XElement svg)
    {
        var v = ((string)svg.Attribute("viewBox")!)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => double.Parse(s, CultureInfo.InvariantCulture))
            .ToArray();
        return new CharacterViewBox(v[0], v[1], v[2], v[3]);
    }

    public static TheoryData<int, string> Characters => new()
    {
        { 0, nameof(PooCharacter.Large) },
        { 1, nameof(PooCharacter.Mini) },
    };

    private static PooCharacter ByName(string name) =>
        name == nameof(PooCharacter.Large) ? PooCharacter.Large : PooCharacter.Mini;

    [Fact]
    public void Pwa_index_has_two_characters()
    {
        Assert.Equal(2, PwaSvgs().Count);
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void ViewBox_matches_pwa(int index, string name)
    {
        Assert.Equal(ViewBoxOf(PwaSvgs()[index]), ByName(name).ViewBox);
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void Body_matches_pwa(int index, string name)
    {
        Assert.Equal(ShapesOf(PwaSvgs()[index], "poo-body"), ByName(name).Body);
    }

    [Theory]
    [MemberData(nameof(Characters))]
    public void Face_matches_pwa(int index, string name)
    {
        Assert.Equal(ShapesOf(PwaSvgs()[index], "poo-face"), ByName(name).Face);
    }

    [Fact]
    public void Shine_matches_pwa_and_only_large_has_it()
    {
        var svgs = PwaSvgs();
        Assert.Equal(ShapesOf(svgs[0], "poo-shine"), PooCharacter.Large.Shine);
        Assert.DoesNotContain(svgs[1].Elements("g"), g => (string?)g.Attribute("class") == "poo-shine");
        Assert.Empty(PooCharacter.Mini.Shine);
    }

    [Fact]
    public void Large_face_mouth_is_a_round_stroke_of_width_10()
    {
        var mouth = Group(PwaSvgs()[0], "poo-face").Elements("path").Single();
        Assert.Equal("10", (string?)mouth.Attribute("stroke-width"));
        Assert.Equal("round", (string?)mouth.Attribute("stroke-linecap"));
        Assert.Equal(10, PooCharacter.Large.FaceStrokeWidth);

        var stroked = Assert.Single(PooCharacter.Large.Face.OfType<CharacterPath>());
        Assert.True(stroked.StrokeOnly);
    }

    [Fact]
    public void Every_path_can_be_parsed()
    {
        foreach (var c in new[] { PooCharacter.Large, PooCharacter.Mini })
        {
            foreach (var p in c.Body.Concat(c.Shine).Concat(c.Face).OfType<CharacterPath>())
            {
                Assert.NotEmpty(p.Commands);
                Assert.Equal(SvgPathCommandKind.MoveTo, p.Commands[0].Kind);
            }
        }
    }

    [Fact]
    public void Shapes_are_read_only()
    {
        Assert.IsNotType<List<CharacterShape>>(PooCharacter.Large.Body);
        Assert.False(PooCharacter.Large.Body is ICollection<CharacterShape> { IsReadOnly: false });
    }

    // ---- 描画の倍率（ViewBox を枠に収める。SVG の preserveAspectRatio="xMidYMid meet" と同じ） ----

    [Fact]
    public void Fit_scales_uniformly_and_centers()
    {
        var box = new CharacterViewBox(112, 76, 288, 334);

        // 横に余る枠: 高さで決まり、左右に余白
        var fit = box.Fit(600, 334);
        Assert.Equal(1, fit.Scale, 6);
        Assert.Equal((600 - 288) / 2.0 - 112, fit.OffsetX, 6);
        Assert.Equal(-76, fit.OffsetY, 6);

        // 縦に余る枠: 幅で決まり、上下に余白
        fit = box.Fit(144, 1000);
        Assert.Equal(0.5, fit.Scale, 6);
        Assert.Equal(-112 * 0.5, fit.OffsetX, 6);
        Assert.Equal((1000 - 334 * 0.5) / 2.0 - 76 * 0.5, fit.OffsetY, 6);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(-1, 100)]
    [InlineData(double.NaN, 100)]
    public void Fit_empty_area_draws_nothing(double width, double height)
    {
        Assert.Equal(0, new CharacterViewBox(0, 0, 10, 10).Fit(width, height).Scale);
    }

    [Fact]
    public void AspectRatio_is_height_over_width()
    {
        Assert.Equal(334 / 288.0, PooCharacter.Large.ViewBox.AspectRatio, 9);
        Assert.Equal(50 / 64.0, PooCharacter.Mini.ViewBox.AspectRatio, 9);
    }
}
