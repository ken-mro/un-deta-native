using UnDeta.Core.Characters;

namespace UnDeta.Core.Tests.Characters;

/// <summary>
/// キャラクターの SVG パス（PWA 版 index.html の d 属性）を絶対座標の命令に直す、必要最小限のパーサ。
/// 対応するのは M / L / Q / Z とその相対形（m / l / q / z）だけ。
/// </summary>
public sealed class SvgPathTests
{
    [Fact]
    public void Parse_AbsoluteMoveQuadClose()
    {
        var commands = SvgPath.Parse("M212 180Q220 120 262 92Z");

        Assert.Equal(
            [
                new SvgPathCommand(SvgPathCommandKind.MoveTo, [new(212, 180)]),
                new SvgPathCommand(SvgPathCommandKind.QuadTo, [new(220, 120), new(262, 92)]),
                new SvgPathCommand(SvgPathCommandKind.Close, []),
            ],
            commands);
    }

    [Fact]
    public void Parse_RelativeQuad_IsMadeAbsoluteFromCurrentPoint()
    {
        var commands = SvgPath.Parse("M232 362q24 20 48 0");

        Assert.Equal(2, commands.Count);
        Assert.Equal(new SvgPathCommand(SvgPathCommandKind.QuadTo, [new(256, 382), new(280, 362)]), commands[1]);
    }

    [Fact]
    public void Parse_ImplicitRepeatedQuad()
    {
        // 命令文字を省略した続きの座標は、同じ命令の繰り返し
        var commands = SvgPath.Parse("M0 0Q1 1 2 2 3 3 4 4");

        Assert.Equal(3, commands.Count);
        Assert.Equal(new SvgPathCommand(SvgPathCommandKind.QuadTo, [new(3, 3), new(4, 4)]), commands[2]);
    }

    [Fact]
    public void Parse_MoveFollowedByPairs_AreLines()
    {
        var commands = SvgPath.Parse("m10 10 5 0l0 5z");

        Assert.Equal(
            [
                new SvgPathCommand(SvgPathCommandKind.MoveTo, [new(10, 10)]),
                new SvgPathCommand(SvgPathCommandKind.LineTo, [new(15, 10)]),
                new SvgPathCommand(SvgPathCommandKind.LineTo, [new(15, 15)]),
                new SvgPathCommand(SvgPathCommandKind.Close, []),
            ],
            commands);
    }

    [Fact]
    public void Parse_CommasNegativeAndDecimalNumbers()
    {
        var commands = SvgPath.Parse("M-1.5,2.25 L3-4.5");

        Assert.Equal(new SvgPathCommand(SvgPathCommandKind.MoveTo, [new(-1.5, 2.25)]), commands[0]);
        Assert.Equal(new SvgPathCommand(SvgPathCommandKind.LineTo, [new(3, -4.5)]), commands[1]);
    }

    [Fact]
    public void Parse_CloseReturnsCurrentPointToSubpathStart()
    {
        var commands = SvgPath.Parse("M10 10L20 10Zl1 1");

        Assert.Equal(new SvgPathCommand(SvgPathCommandKind.LineTo, [new(11, 11)]), commands[^1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Q1 1 2 2")]          // M で始まらない
    [InlineData("M1")]                // 座標が足りない
    [InlineData("M1 2Q3 4 5")]        // 座標が足りない
    [InlineData("M1 2C3 4 5 6 7 8")]  // 対応していない命令
    [InlineData("M1 2 x")]            // 数でない
    public void Parse_RejectsUnsupportedOrMalformed(string data)
    {
        Assert.Throws<FormatException>(() => SvgPath.Parse(data));
    }

    [Fact]
    public void Parse_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => SvgPath.Parse(null!));
    }
}
