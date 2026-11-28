using UnDeta.Core.Effects;

namespace UnDeta.App.Controls;

/// <summary>
/// 押したときの演出の再生（ホームと記録シートで共通）。文字・粒・各時点の見た目・モーション軽減は
/// <see cref="CelebrationEffect"/>（Core）が決め、ここは毎フレームそれを当てるだけ。
/// </summary>
public partial class CelebrationView : ContentView
{
	private const string CelebrationAnimation = "celebration";

	private readonly List<(BoxView View, CelebrationSparkle Sparkle)> _sparkles = [];
	private int _generation;

	public CelebrationView()
	{
		InitializeComponent();
	}

	/// <summary>演出を出す（再生中なら止めてから出し直す）。<see cref="CelebrationEffect.Duration"/> がたつと消える。</summary>
	public void Show(CelebrationEffect effect)
	{
		ArgumentNullException.ThrowIfNull(effect);

		Stop();
		var generation = _generation;

		BubbleText.Text = effect.Text;
		foreach (var sparkle in effect.Sparkles)
		{
			var view = new BoxView
			{
				WidthRequest = CelebrationEffect.SparkleSize,
				HeightRequest = CelebrationEffect.SparkleSize,
				CornerRadius = CelebrationEffect.SparkleSize / 2,
				HorizontalOptions = LayoutOptions.Center,
				VerticalOptions = LayoutOptions.Center,
				InputTransparent = true,
			};
			if (CelebrationEffect.HexOf(sparkle.Color) is { } hex)
			{
				view.Color = Color.FromArgb(hex);
			}
			else
			{
				view.SetAppThemeColor(BoxView.ColorProperty, Theme("AccentLight"), Theme("AccentDark"));
			}
			SparkleLayer.Children.Add(view);
			_sparkles.Add((view, sparkle));
		}

		Apply(effect, TimeSpan.Zero);
		IsVisible = true;

		if (effect.IsAnimated)
		{
			var total = effect.Duration.TotalMilliseconds;
			new Animation(ms => Apply(effect, TimeSpan.FromMilliseconds(ms)), 0, total)
				.Commit(this, CelebrationAnimation, 16, (uint)total, Easing.Linear, (_, cancelled) =>
				{
					if (!cancelled)
					{
						Hide(generation);
					}
				});
		}
		else
		{
			// モーション軽減: 動かさずに文字だけを出し、時間が来たら消す。
			// （Android の「アニメーションを削除」では Animation が即座に終わるので、タイマーで消す）
			Dispatcher.StartTimer(effect.Duration, () =>
			{
				Hide(generation);
				return false;
			});
		}
	}

	/// <summary>再生中の演出を止めて隠す。</summary>
	public void Stop()
	{
		_generation++;
		this.AbortAnimation(CelebrationAnimation);
		IsVisible = false;
		SparkleLayer.Children.Clear();
		_sparkles.Clear();
	}

	private void Apply(CelebrationEffect effect, TimeSpan elapsed)
	{
		var pop = effect.PopAt(elapsed);
		Bubble.Opacity = pop.Opacity;
		Bubble.TranslationY = pop.OffsetY;
		Bubble.Scale = pop.Scale;

		foreach (var (view, sparkle) in _sparkles)
		{
			var frame = effect.SparkleAt(sparkle, elapsed);
			view.Opacity = frame.Opacity;
			view.TranslationX = frame.X;
			view.TranslationY = frame.Y;
			view.Scale = frame.Scale;
		}
	}

	private void Hide(int generation)
	{
		if (generation == _generation)
		{
			Stop();
		}
	}

	private static Color Theme(string key) =>
		Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
			? color
			: Colors.Transparent;
}
