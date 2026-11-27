using System.Globalization;

namespace UnDeta.Core.Characters;

/// <summary>SVG パスの点（ViewBox の座標）。</summary>
public readonly record struct SvgPoint(double X, double Y);

/// <summary>SVG パスの命令の種類（このアプリのキャラクターに必要なものだけ）。</summary>
public enum SvgPathCommandKind
{
    /// <summary>移動（新しい部分パスの開始）。点は1つ。</summary>
    MoveTo,

    /// <summary>直線。点は1つ。</summary>
    LineTo,

    /// <summary>2次ベジェ曲線。点は2つ（制御点・終点）。</summary>
    QuadTo,

    /// <summary>部分パスを閉じる。点なし。</summary>
    Close,
}

/// <summary>絶対座標に直した SVG パスの命令。</summary>
public sealed record SvgPathCommand(SvgPathCommandKind Kind, IReadOnlyList<SvgPoint> Points)
{
    public bool Equals(SvgPathCommand? other) =>
        other is not null && Kind == other.Kind && Points.SequenceEqual(other.Points);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        foreach (var p in Points)
        {
            hash.Add(p);
        }
        return hash.ToHashCode();
    }
}

/// <summary>
/// SVG の d 属性を絶対座標の命令に直す、必要最小限のパーサ（M / L / Q / Z とその相対形）。
/// PWA 版の SVG を描画するためだけのもので、ほかの命令（C・A など）は <see cref="FormatException"/>。
/// </summary>
public static class SvgPath
{
    public static IReadOnlyList<SvgPathCommand> Parse(string data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var reader = new Reader(data);
        var commands = new List<SvgPathCommand>();
        var current = new SvgPoint(0, 0);
        var start = current;
        char? command = null;

        while (reader.SkipSeparators())
        {
            if (reader.TryReadCommand(out var c))
            {
                command = c;
                if (commands.Count == 0 && c is not ('M' or 'm'))
                {
                    throw new FormatException("A path must start with a move command.");
                }
            }
            else if (command is null or 'Z' or 'z')
            {
                throw new FormatException("Coordinates without a command.");
            }

            switch (command)
            {
                case 'M' or 'm':
                {
                    var p = reader.ReadPoint(command == 'm' ? current : default);
                    commands.Add(new SvgPathCommand(SvgPathCommandKind.MoveTo, [p]));
                    current = start = p;
                    // 続きの座標は直線（M→L、m→l）
                    command = command == 'm' ? 'l' : 'L';
                    break;
                }
                case 'L' or 'l':
                {
                    var p = reader.ReadPoint(command == 'l' ? current : default);
                    commands.Add(new SvgPathCommand(SvgPathCommandKind.LineTo, [p]));
                    current = p;
                    break;
                }
                case 'Q' or 'q':
                {
                    var origin = command == 'q' ? current : default;
                    var control = reader.ReadPoint(origin);
                    var end = reader.ReadPoint(origin);
                    commands.Add(new SvgPathCommand(SvgPathCommandKind.QuadTo, [control, end]));
                    current = end;
                    break;
                }
                case 'Z' or 'z':
                    commands.Add(new SvgPathCommand(SvgPathCommandKind.Close, []));
                    current = start;
                    break;
                default:
                    throw new FormatException("Unsupported path command.");
            }
        }

        if (commands.Count == 0)
        {
            throw new FormatException("The path is empty.");
        }
        return commands.AsReadOnly();
    }

    private sealed class Reader(string text)
    {
        private int _pos;

        /// <summary>空白・カンマを読み飛ばし、まだ続きがあれば true。</summary>
        public bool SkipSeparators()
        {
            while (_pos < text.Length && (char.IsWhiteSpace(text[_pos]) || text[_pos] == ','))
            {
                _pos++;
            }
            return _pos < text.Length;
        }

        public bool TryReadCommand(out char command)
        {
            command = text[_pos];
            if (!char.IsAsciiLetter(command) || command is 'e' or 'E')
            {
                return false;
            }
            _pos++;
            return true;
        }

        public SvgPoint ReadPoint(SvgPoint origin)
        {
            var x = ReadNumber();
            var y = ReadNumber();
            return new SvgPoint(origin.X + x, origin.Y + y);
        }

        private double ReadNumber()
        {
            if (!SkipSeparators())
            {
                throw new FormatException("A coordinate is missing.");
            }

            var begin = _pos;
            if (text[_pos] is '+' or '-')
            {
                _pos++;
            }
            var digits = SkipDigits();
            if (_pos < text.Length && text[_pos] == '.')
            {
                _pos++;
                digits += SkipDigits();
            }
            if (digits == 0)
            {
                throw new FormatException("A coordinate is not a number.");
            }
            if (_pos < text.Length && text[_pos] is 'e' or 'E')
            {
                _pos++;
                if (_pos < text.Length && text[_pos] is '+' or '-')
                {
                    _pos++;
                }
                if (SkipDigits() == 0)
                {
                    throw new FormatException("A coordinate is not a number.");
                }
            }

            return double.Parse(text.AsSpan(begin, _pos - begin), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private int SkipDigits()
        {
            var begin = _pos;
            while (_pos < text.Length && char.IsAsciiDigit(text[_pos]))
            {
                _pos++;
            }
            return _pos - begin;
        }
    }
}
