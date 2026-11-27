using Microsoft.Maui.Layouts;
using UnDeta.Core.Effects;
using UnDeta.Core.Layout;
using UnDeta.Core.Startup;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// ホーム。表示と操作は <see cref="HomeLabels"/>（Core）にバインドし、ここは押している間の見た目、
/// 押したときの演出の再生、表示時の読み直し、バックアップ画面・「このアプリについて」への移動だけ。演出の中身（文字・粒・各時点の見た目・モーション軽減）は
/// <see cref="CelebrationEffect"/> が決める。大きさに応じた組み方（1列／中央寄せ／2列、低い横向きでボタンを横並び）は
/// <see cref="HomeLayoutPlan"/> が決め、ここは大きさが変わるたびにそれを当てるだけ。
/// </summary>
public partial class MainPage : ContentPage
{
	private const string CelebrationAnimation = "celebration";

	private readonly AppSession _session;
	private readonly HomeLabels _labels;
	private readonly List<(BoxView View, CelebrationSparkle Sparkle)> _sparkles = [];
	private int _celebrationGeneration;
	private bool _navigating;
	private HomeLayoutPlan? _layoutPlan;

	public MainPage(HomeLabels labels, CalendarLabels calendar, HeatmapLabels heatmap, BackupLabels backup, AboutViewModel about, AppSession session)
	{
		ArgumentNullException.ThrowIfNull(labels);
		ArgumentNullException.ThrowIfNull(calendar);
		ArgumentNullException.ThrowIfNull(heatmap);
		ArgumentNullException.ThrowIfNull(backup);
		ArgumentNullException.ThrowIfNull(about);
		ArgumentNullException.ThrowIfNull(session);

		InitializeComponent();
		_session = session;
		_labels = labels;
		BindingContext = labels;
		MonthCalendar.BindingContext = calendar;
		HistoryHeatmap.BindingContext = heatmap;
		BackupReminder.BindingContext = backup;
		OpenBackupButton.BindingContext = backup;
		OpenAboutButton.BindingContext = about;
		CelebrationLayer.Margin = new Thickness(0, CelebrationEffect.TopOffset, 0, 0);
		CelebrationText.SetAppThemeColor(Label.TextColorProperty, Theme("TextLight"), Theme("TextDark"));
		ApplyLayout(HomeLayoutPlan.For(AdaptiveLayout.For(Width, Height)));
		SizeChanged += OnPageSizeChanged;
	}

	/// <summary>回転・開閉・分割表示などで大きさが変わったら組み方を決め直す（同じなら何もしない）。</summary>
	private void OnPageSizeChanged(object? sender, EventArgs e) =>
		ApplyLayout(HomeLayoutPlan.For(AdaptiveLayout.For(Width, Height)));

	private void ApplyLayout(HomeLayoutPlan plan)
	{
		if (_layoutPlan == plan)
		{
			return;
		}

		_layoutPlan = plan;

		HomeGrid.MaximumWidthRequest = plan.MaxWidth;
		HomeGrid.ColumnSpacing = plan.ColumnGap;
		var columns = new ColumnDefinitionCollection();
		for (var i = 0; i < plan.ColumnCount; i++)
		{
			columns.Add(new ColumnDefinition(GridLength.Star));
		}
		HomeGrid.ColumnDefinitions = columns;
		var rows = new RowDefinitionCollection();
		var rowCount = Math.Max(plan.Primary.Row, Math.Max(plan.Secondary.Row, plan.Footer.Row)) + 1;
		for (var i = 0; i < rowCount; i++)
		{
			rows.Add(new RowDefinition(GridLength.Auto));
		}
		HomeGrid.RowDefinitions = rows;
		Place(PrimaryArea, plan.Primary);
		Place(SecondaryArea, plan.Secondary);
		Place(FooterArea, plan.Footer);

		var horizontal = plan.RecordButtonsHorizontal;
		RecordButtons.Direction = horizontal ? FlexDirection.Row : FlexDirection.Column;
		RecordButtons.Wrap = horizontal ? FlexWrap.Wrap : FlexWrap.NoWrap;
		LittleButtonFrame.Margin = horizontal ? new Thickness(16, 0, 0, 0) : new Thickness(0, 16, 0, 0);
		DonePoo.WidthRequest = plan.DoneCharacterWidth;
	}

	private static void Place(BindableObject view, GridPlacement placement)
	{
		Grid.SetRow(view, placement.Row);
		Grid.SetColumn(view, placement.Column);
		Grid.SetColumnSpan(view, placement.ColumnSpan);
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_labels.CelebrationShown += OnCelebrationShown;
		// 初期化前は何もしない（初期化が終わると AppSession が全画面を読み込む）
		_session.RefreshAll();
	}

	protected override void OnDisappearing()
	{
		_labels.CelebrationShown -= OnCelebrationShown;
		StopCelebration();
		base.OnDisappearing();
	}

	/// <summary>導線・催促の「バックアップする」: バックアップ画面へ（連打しても1つだけ開く）。</summary>
	private async void OnOpenBackupClicked(object? sender, EventArgs e) => await NavigateAsync(AppShell.BackupRoute);

	/// <summary>導線: 「このアプリについて」へ。</summary>
	private async void OnOpenAboutClicked(object? sender, EventArgs e) => await NavigateAsync(AppShell.AboutRoute);

	private async Task NavigateAsync(string route)
	{
		if (_navigating || Shell.Current is not { } shell)
		{
			return;
		}

		_navigating = true;
		try
		{
			await shell.GoToAsync(route);
		}
		finally
		{
			_navigating = false;
		}
	}

	private void OnDonePressed(object? sender, EventArgs e) => DonePoo.SetPressed(true);

	private void OnDoneReleased(object? sender, EventArgs e) => DonePoo.SetPressed(false);

	private void OnLittlePressed(object? sender, EventArgs e) => LittlePoo.SetPressed(true);

	private void OnLittleReleased(object? sender, EventArgs e) => LittlePoo.SetPressed(false);

	private void OnCelebrationShown(object? sender, CelebrationEffect effect)
	{
		StopCelebration();
		var generation = _celebrationGeneration;

		CelebrationText.Text = effect.Text;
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
		CelebrationLayer.IsVisible = true;

		if (effect.IsAnimated)
		{
			var total = effect.Duration.TotalMilliseconds;
			new Animation(ms => Apply(effect, TimeSpan.FromMilliseconds(ms)), 0, total)
				.Commit(this, CelebrationAnimation, 16, (uint)total, Easing.Linear, (_, cancelled) =>
				{
					if (!cancelled)
					{
						HideCelebration(generation);
					}
				});
		}
		else
		{
			// モーション軽減: 動かさずに文字だけを出し、時間が来たら消す。
			// （Android の「アニメーションを削除」では Animation が即座に終わるので、タイマーで消す）
			Dispatcher.StartTimer(effect.Duration, () =>
			{
				HideCelebration(generation);
				return false;
			});
		}
	}

	private void Apply(CelebrationEffect effect, TimeSpan elapsed)
	{
		var pop = effect.PopAt(elapsed);
		CelebrationBubble.Opacity = pop.Opacity;
		CelebrationBubble.TranslationY = pop.OffsetY;
		CelebrationBubble.Scale = pop.Scale;

		foreach (var (view, sparkle) in _sparkles)
		{
			var frame = effect.SparkleAt(sparkle, elapsed);
			view.Opacity = frame.Opacity;
			view.TranslationX = frame.X;
			view.TranslationY = frame.Y;
			view.Scale = frame.Scale;
		}
	}

	private void HideCelebration(int generation)
	{
		if (generation == _celebrationGeneration)
		{
			StopCelebration();
		}
	}

	/// <summary>再生中の演出を止めて隠す（続けて押したときは前の演出を止めてから出し直す）。</summary>
	private void StopCelebration()
	{
		_celebrationGeneration++;
		this.AbortAnimation(CelebrationAnimation);
		CelebrationLayer.IsVisible = false;
		SparkleLayer.Children.Clear();
		_sparkles.Clear();
	}

	private static Color Theme(string key) =>
		Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
			? color
			: Colors.Transparent;
}
