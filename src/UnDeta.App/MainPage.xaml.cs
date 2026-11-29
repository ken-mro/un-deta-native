using Microsoft.Maui.Layouts;
using UnDeta.Core.Effects;
using UnDeta.Core.Layout;
using UnDeta.Core.Services;
using UnDeta.Core.Startup;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// ホーム。表示と操作は <see cref="HomeLabels"/>（Core）にバインドし、ここは押している間の見た目、
/// 押したときの演出の再生、表示時の読み直し、バックアップ画面・「このアプリについて」への移動だけ。2列の右の列のタブは
/// <see cref="HomeTabsViewModel"/>（Core）が持つ。演出の中身（文字・粒・各時点の見た目・モーション軽減）は
/// <see cref="CelebrationEffect"/> が決める。大きさに応じた組み方（1列／中央寄せ／2列、低い横向きでボタンを横並び）は
/// <see cref="HomeLayoutPlan"/> が決め、ここは大きさが変わるたびにそれを当てるだけ。
/// </summary>
public partial class MainPage : ContentPage
{
	private readonly AppSession _session;
	private readonly HomeLabels _labels;
	private bool _navigating;
	private HomeLayoutPlan? _layoutPlan;
	private readonly InfoBubbleGroup _infoBubbles;
	private readonly HomeTabsViewModel _tabs;

	public MainPage(
		HomeLabels labels, CalendarLabels calendar, HeatmapLabels heatmap, BackupLabels backup, AboutViewModel about, AppSession session,
		IMotionPreferences motion, HomeTabsViewModel tabs)
	{
		ArgumentNullException.ThrowIfNull(tabs);
		ArgumentNullException.ThrowIfNull(labels);
		ArgumentNullException.ThrowIfNull(motion);
		ArgumentNullException.ThrowIfNull(calendar);
		ArgumentNullException.ThrowIfNull(heatmap);
		ArgumentNullException.ThrowIfNull(backup);
		ArgumentNullException.ThrowIfNull(about);
		ArgumentNullException.ThrowIfNull(session);

		InitializeComponent();
		_session = session;
		_labels = labels;
		BindingContext = labels;
		MonthCalendar.Motion = motion;
		MonthCalendar.BindingContext = calendar;
		HistoryHeatmap.BindingContext = heatmap;
		_tabs = tabs;
		SecondaryArea.BindingContext = tabs;
		BackupReminder.BindingContext = backup;
		OpenBackupButton.BindingContext = backup;
		OpenAboutButton.BindingContext = about;
		Celebration.Margin = new Thickness(0, CelebrationEffect.TopOffset, 0, 0);

		// 説明の ⓘ の吹き出し: 開くのは1つだけ。吹き出しの外側（ボタン以外の場所）をタップしたら閉じる
		_infoBubbles = new InfoBubbleGroup(calendar.BulkInfo, heatmap.Info);
		var outsideTap = new TapGestureRecognizer();
		outsideTap.Tapped += (_, _) => _infoBubbles.CloseAll();
		HomeGrid.GestureRecognizers.Add(outsideTap);
		// タブを切り替えたら、隠れる方の吹き出しが開いたまま残らないよう閉じる
		_tabs.SelectionChanged += (_, _) => _infoBubbles.CloseAll();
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

		// 開閉で1列↔2列が切り替わったら先頭に戻す（前の位置のままだと右の列のタブが上に隠れる）
		var scrollToTop = HomeLayoutPlan.ShouldScrollToTop(_layoutPlan, plan);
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
		for (var i = 0; i < plan.RowCount; i++)
		{
			// 2列では最後の行を残りいっぱいにして、右の列が長いときの余りを導線の下に回す（導線はホームのすぐ下に詰める）
			var last = i == plan.RowCount - 1;
			rows.Add(new RowDefinition(last && plan.LastRowFills ? GridLength.Star : GridLength.Auto));
		}
		HomeGrid.RowDefinitions = rows;
		Place(PrimaryArea, plan.Primary);
		Place(SecondaryArea, plan.Secondary);
		Place(FooterArea, plan.Footer);

		// 2列では右の列の上にタブを出し、選んだ方だけを出す。1列ではタブなしで両方を縦に並べる
		_tabs.IsTwoColumn = plan.ShowTabs;
		MonthCalendar.Margin = plan.ShowTabs ? new Thickness(0) : new Thickness(0, 16, 0, 0);
		MonthCalendar.ShowHeading = plan.ShowSectionHeadings;
		HistoryHeatmap.ShowHeading = plan.ShowSectionHeadings;

		var horizontal = plan.RecordButtonsHorizontal;
		RecordButtons.Direction = horizontal ? FlexDirection.Row : FlexDirection.Column;
		RecordButtons.Wrap = horizontal ? FlexWrap.Wrap : FlexWrap.NoWrap;
		LittleButtonFrame.Margin = horizontal ? new Thickness(16, 0, 0, 0) : new Thickness(0, 16, 0, 0);
		DonePoo.WidthRequest = plan.DoneCharacterWidth;

		if (scrollToTop)
		{
			// 組み直しが終わってから戻す
			Dispatcher.Dispatch(async () => await HomeScroll.ScrollToAsync(0, 0, false));
		}
	}

	private static void Place(BindableObject view, GridPlacement placement)
	{
		Grid.SetRow(view, placement.Row);
		Grid.SetColumn(view, placement.Column);
		Grid.SetColumnSpan(view, placement.ColumnSpan);
		Grid.SetRowSpan(view, placement.RowSpan);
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
		Celebration.Stop();
		_infoBubbles.CloseAll();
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

	private void OnCelebrationShown(object? sender, CelebrationEffect effect) => Celebration.Show(effect);
}
