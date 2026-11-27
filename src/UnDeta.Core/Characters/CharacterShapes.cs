namespace UnDeta.Core.Characters;

/// <summary>キャラクターを形づくる図形（座標は ViewBox の単位）。</summary>
public abstract record CharacterShape;

/// <summary>角丸の四角（SVG の rect、rx = ry）。</summary>
public sealed record CharacterRoundRect(double X, double Y, double Width, double Height, double Radius) : CharacterShape;

/// <summary>円（SVG の circle）。</summary>
public sealed record CharacterCircle(double CenterX, double CenterY, double Radius) : CharacterShape;

/// <summary>パス（SVG の path）。<paramref name="StrokeOnly"/> なら塗らずに線だけ描く（fill="none"）。</summary>
public sealed record CharacterPath : CharacterShape
{
    public CharacterPath(string data, bool strokeOnly)
    {
        Data = data;
        StrokeOnly = strokeOnly;
        Commands = SvgPath.Parse(data);
    }

    /// <summary>SVG の d 属性（PWA 版と同じ文字列）。</summary>
    public string Data { get; }

    public bool StrokeOnly { get; }

    /// <summary>絶対座標に直した命令。</summary>
    public IReadOnlyList<SvgPathCommand> Commands { get; }

    public bool Equals(CharacterPath? other) =>
        other is not null && Data == other.Data && StrokeOnly == other.StrokeOnly;

    public override int GetHashCode() => HashCode.Combine(Data, StrokeOnly);
}

/// <summary>ViewBox を枠に収めたときの変換（描画座標 = ViewBox 座標 × Scale + Offset）。</summary>
public readonly record struct CharacterFit(double Scale, double OffsetX, double OffsetY);

/// <summary>SVG の viewBox。</summary>
public sealed record CharacterViewBox(double X, double Y, double Width, double Height)
{
    /// <summary>高さ ÷ 幅（画面側で幅から高さを決めるのに使う）。</summary>
    public double AspectRatio => Height / Width;

    /// <summary>
    /// 幅 × 高さの枠に、縦横比を保って収まる最大の大きさで中央に置く（SVG の既定 xMidYMid meet）。
    /// 枠が空なら Scale = 0（何も描かない）。
    /// </summary>
    public CharacterFit Fit(double width, double height)
    {
        if (!(width > 0) || !(height > 0) || double.IsInfinity(width) || double.IsInfinity(height))
        {
            return default;
        }

        var scale = Math.Min(width / Width, height / Height);
        return new CharacterFit(
            scale,
            ((width - (Width * scale)) / 2) - (X * scale),
            ((height - (Height * scale)) / 2) - (Y * scale));
    }
}
