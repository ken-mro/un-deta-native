using UnDeta.Core.Characters;

namespace UnDeta.App.Controls;

/// <summary>
/// ホームのうんちキャラクター（PWA 版の SVG を Core の <see cref="PooCharacter"/> から描く）。
/// 見た目だけで、押す操作・読み上げはこれを含むボタン側が持つ。
/// 大きさは幅から縦横比で決める（固定の高さにしない）。
/// </summary>
public sealed class PooView : GraphicsView, IDrawable
{
    /// <summary>PWA 版の drop-shadow(0 6px 0 rgba(0, 0, 0, 0.16)) の色。</summary>
    private static readonly Color ShadowColor = Color.FromRgba(0, 0, 0, 0.16);

    public static readonly BindableProperty CharacterProperty = BindableProperty.Create(
        nameof(Character), typeof(PooCharacter), typeof(PooView), PooCharacter.Large, propertyChanged: OnShapeChanged);

    public static readonly BindableProperty BodyColorProperty = BindableProperty.Create(
        nameof(BodyColor), typeof(Color), typeof(PooView), Colors.Transparent, propertyChanged: OnColorChanged);

    public static readonly BindableProperty FaceColorProperty = BindableProperty.Create(
        nameof(FaceColor), typeof(Color), typeof(PooView), Colors.Transparent, propertyChanged: OnColorChanged);

    public static readonly BindableProperty ShadowOffsetProperty = BindableProperty.Create(
        nameof(ShadowOffset), typeof(double), typeof(PooView), 0d, propertyChanged: OnShapeChanged);

    public PooView()
    {
        Drawable = this;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        // 押したときは下端を基準に少しつぶれる（PWA 版の transform-origin: 50% 100%）
        AnchorX = 0.5;
        AnchorY = 1;
    }

    public PooCharacter Character
    {
        get => (PooCharacter)GetValue(CharacterProperty);
        set => SetValue(CharacterProperty, value);
    }

    /// <summary>体の色（強調色）。</summary>
    public Color BodyColor
    {
        get => (Color)GetValue(BodyColorProperty);
        set => SetValue(BodyColorProperty, value);
    }

    /// <summary>顔の色（強調色の上の文字色）。</summary>
    public Color FaceColor
    {
        get => (Color)GetValue(FaceColorProperty);
        set => SetValue(FaceColorProperty, value);
    }

    /// <summary>下に落とす影のずれ（0 なら影なし）。</summary>
    public double ShadowOffset
    {
        get => (double)GetValue(ShadowOffsetProperty);
        set => SetValue(ShadowOffsetProperty, value);
    }

    /// <summary>押している間は少しつぶす（PWA 版の :active の scale）。</summary>
    public void SetPressed(bool pressed)
    {
        var mini = Character == PooCharacter.Mini;
        ScaleX = pressed ? (mini ? 1.08 : 1.06) : 1;
        ScaleY = pressed ? (mini ? 0.86 : 0.88) : 1;
    }

    protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
    {
        var aspect = Character.ViewBox.AspectRatio;
        var shadow = Math.Max(0, ShadowOffset);

        var width = widthConstraint;
        if (WidthRequest > 0)
        {
            width = Math.Min(width, WidthRequest);
        }
        if (MaximumWidthRequest > 0)
        {
            width = Math.Min(width, MaximumWidthRequest);
        }
        if (double.IsInfinity(width) || double.IsNaN(width))
        {
            width = 48;
        }

        var height = (width * aspect) + shadow;
        if (!double.IsInfinity(heightConstraint) && height > heightConstraint && heightConstraint > shadow)
        {
            height = heightConstraint;
            width = (height - shadow) / aspect;
        }
        return new Size(width, height);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var character = Character;
        var shadow = (float)Math.Max(0, ShadowOffset);
        var fit = character.ViewBox.Fit(Width, Height - shadow);
        if (fit.Scale <= 0)
        {
            return;
        }

        if (shadow > 0)
        {
            canvas.FillColor = ShadowColor;
            Fill(canvas, character.Body, fit, shadow);
        }

        canvas.FillColor = BodyColor;
        Fill(canvas, character.Body, fit, 0);

        canvas.FillColor = Colors.White.WithAlpha(PooCharacter.ShineOpacity);
        Fill(canvas, character.Shine, fit, 0);

        canvas.FillColor = FaceColor;
        Fill(canvas, character.Face.Where(s => s is not CharacterPath { StrokeOnly: true }), fit, 0);

        canvas.StrokeColor = FaceColor;
        canvas.StrokeSize = (float)(character.FaceStrokeWidth * fit.Scale);
        canvas.StrokeLineCap = LineCap.Round;
        foreach (var path in character.Face.OfType<CharacterPath>().Where(p => p.StrokeOnly))
        {
            canvas.DrawPath(ToPath(path, fit, 0));
        }
    }

    private static void Fill(ICanvas canvas, IEnumerable<CharacterShape> shapes, CharacterFit fit, float dy)
    {
        var s = (float)fit.Scale;
        foreach (var shape in shapes)
        {
            switch (shape)
            {
                case CharacterRoundRect r:
                    canvas.FillRoundedRectangle(
                        ToX(r.X, fit), ToY(r.Y, fit) + dy, (float)r.Width * s, (float)r.Height * s, (float)r.Radius * s);
                    break;
                case CharacterCircle c:
                    canvas.FillCircle(ToX(c.CenterX, fit), ToY(c.CenterY, fit) + dy, (float)c.Radius * s);
                    break;
                case CharacterPath p:
                    canvas.FillPath(ToPath(p, fit, dy));
                    break;
            }
        }
    }

    private static PathF ToPath(CharacterPath shape, CharacterFit fit, float dy)
    {
        var path = new PathF();
        foreach (var command in shape.Commands)
        {
            var p = command.Points;
            switch (command.Kind)
            {
                case SvgPathCommandKind.MoveTo:
                    path.MoveTo(ToX(p[0].X, fit), ToY(p[0].Y, fit) + dy);
                    break;
                case SvgPathCommandKind.LineTo:
                    path.LineTo(ToX(p[0].X, fit), ToY(p[0].Y, fit) + dy);
                    break;
                case SvgPathCommandKind.QuadTo:
                    path.QuadTo(ToX(p[0].X, fit), ToY(p[0].Y, fit) + dy, ToX(p[1].X, fit), ToY(p[1].Y, fit) + dy);
                    break;
                case SvgPathCommandKind.Close:
                    path.Close();
                    break;
            }
        }
        return path;
    }

    private static float ToX(double x, CharacterFit fit) => (float)((x * fit.Scale) + fit.OffsetX);

    private static float ToY(double y, CharacterFit fit) => (float)((y * fit.Scale) + fit.OffsetY);

    private static void OnShapeChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (PooView)bindable;
        view.InvalidateMeasure();
        view.Invalidate();
    }

    private static void OnColorChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((PooView)bindable).Invalidate();
}
