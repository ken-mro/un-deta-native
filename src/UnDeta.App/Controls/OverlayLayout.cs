using Microsoft.Maui.Layouts;

namespace UnDeta.App.Controls;

/// <summary>
/// 最初の子（欄の中身）の大きさだけで自分の大きさを決め、2つ目以降の子（吹き出しなど）はその上に重ねる入れ物。
/// 重ねた子は自分の大きさに影響しないので、吹き出しを開いても下の内容はずれない（SPEC「機能」4・5 の ⓘ）。
/// 重ねた子は左上に置き、位置は子の TranslationX / TranslationY で決める。
/// </summary>
public sealed class OverlayLayout : Layout
{
	protected override ILayoutManager CreateLayoutManager() => new OverlayLayoutManager(this);

	private sealed class OverlayLayoutManager(OverlayLayout layout) : ILayoutManager
	{
		public Size Measure(double widthConstraint, double heightConstraint)
		{
			var size = Size.Zero;
			for (var i = 0; i < layout.Count; i++)
			{
				var child = layout[i];
				if (child.Visibility == Visibility.Collapsed)
				{
					continue;
				}

				// 重ねる子も測っておく（並べるときに大きさを使う）。高さは制限しない
				var measured = child.Measure(widthConstraint, i == 0 ? heightConstraint : double.PositiveInfinity);
				if (i == 0)
				{
					size = measured;
				}
			}

			return size;
		}

		public Size ArrangeChildren(Rect bounds)
		{
			for (var i = 0; i < layout.Count; i++)
			{
				var child = layout[i];
				if (child.Visibility == Visibility.Collapsed)
				{
					continue;
				}

				child.Arrange(i == 0
					? bounds
					: new Rect(bounds.X, bounds.Y, Math.Min(child.DesiredSize.Width, bounds.Width), child.DesiredSize.Height));
			}

			return bounds.Size;
		}
	}
}
