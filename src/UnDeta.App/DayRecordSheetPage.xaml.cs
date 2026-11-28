using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using UnDeta.Core.Effects;
using UnDeta.Core.Services;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// 日付を指定した記録シート（下から出るカード）。表示と判断は <see cref="DayRecordSheetViewModel"/>（Core）にバインドし、
/// ここは出し入れの動き、押している間の見た目、演出の再生、選んだ後に閉じること、外側のタップ・スワイプ・戻るボタンでのキャンセルだけ。
/// キャラクターを選んだら <see cref="DayRecordSheetViewModel.CloseDelay"/>（演出の長さ）だけ待ってから閉じる。
/// </summary>
public partial class DayRecordSheetPage : ContentPage
{
	private const string ScrimAnimation = "scrim";
	private const double ScrimAlpha = 0.45;
	private const uint SlideMilliseconds = 250;

	/// <summary>カードの上に残す、暗くした部分の最小の高さ（外側をタップして閉じられるように）。</summary>
	private const double MinScrimHeight = 48;

	/// <summary>下へこれだけ引っぱって離したら閉じる。</summary>
	private const double DismissDistance = 80;

	private readonly DayRecordSheetViewModel _sheet;
	private readonly IMotionPreferences _motion;
	private readonly TaskCompletionSource _closed = new();
	private bool _shown;
	private bool _closing;
	private double _panY;

	public DayRecordSheetPage(DayRecordSheetViewModel sheet, IMotionPreferences motion)
	{
		ArgumentNullException.ThrowIfNull(sheet);
		ArgumentNullException.ThrowIfNull(motion);

		InitializeComponent();
		_sheet = sheet;
		_motion = motion;
		BindingContext = sheet;
		Celebration.Margin = new Thickness(0, CelebrationEffect.TopOffset, 0, 0);

		// iOS: 後ろの画面を残したまま重ねる（背景を透かす）
		On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.OverFullScreen);

		sheet.CelebrationShown += OnCelebrationShown;
		CardScroll.SizeChanged += (_, _) => FitCardHeight();
		SizeChanged += (_, _) => FitCardHeight();
		_ = CloseWhenChosenAsync();
	}

	/// <summary>シートが閉じたら終わる。</summary>
	public Task Closed => _closed.Task;

	protected override void OnAppearing()
	{
		base.OnAppearing();
		if (_shown)
		{
			return;
		}

		_shown = true;
		Dispatcher.Dispatch(SlideIn);
	}

	protected override void OnDisappearing()
	{
		// 閉じる操作を経ずに消えた（OS が閉じたなど）ときもキャンセルとして終える
		_sheet.Cancel();
		Celebration.Stop();
		_sheet.CelebrationShown -= OnCelebrationShown;
		base.OnDisappearing();
		if (_closing)
		{
			return;
		}

		_closing = true;
		_closed.TrySetResult();
	}

	/// <summary>戻るボタン（Android）: キャンセル。選んだ後の演出中なら、待たずに閉じる。</summary>
	protected override bool OnBackButtonPressed()
	{
		if (_sheet.IsChosen)
		{
			_ = CloseAsync();
		}
		else
		{
			_sheet.Cancel();
		}
		return true;
	}

	/// <summary>
	/// スクロールの高さを中身に合わせる（ScrollView は与えられた高さいっぱいに広がるため）。
	/// 画面に収まらないときは、上に暗い部分を残してその中でスクロールする。
	/// </summary>
	private void FitCardHeight()
	{
		var width = CardScroll.Width;
		if (width <= 0 || Height <= 0)
		{
			return;
		}

		// 中身が本来ほしい高さ（ScrollView の中は高さの制限なしで測る）
		var content = SheetContent.Measure(width, double.PositiveInfinity).Height;

		var available = Height - Card.Padding.VerticalThickness - MinScrimHeight;
		var height = Math.Max(0, Math.Min(content, available));
		if (Math.Abs(CardScroll.HeightRequest - height) > 0.5)
		{
			CardScroll.HeightRequest = height;
		}
	}

	private void OnScrimTapped(object? sender, TappedEventArgs e) => _sheet.Cancel();

	private void OnCardPanUpdated(object? sender, PanUpdatedEventArgs e)
	{
		if (_sheet.IsChosen || _closing)
		{
			return;
		}

		switch (e.StatusType)
		{
			case GestureStatus.Running:
				// Android では Completed に移動量が来ないので、動いている間の値を覚えておく
				_panY = Math.Max(0, e.TotalY);
				Card.TranslationY = _panY;
				break;
			case GestureStatus.Completed:
			case GestureStatus.Canceled:
				if (_panY >= DismissDistance)
				{
					_sheet.Cancel();
				}
				else
				{
					Card.TranslationY = 0;
				}
				_panY = 0;
				break;
			default:
				break;
		}
	}

	private void OnDonePressed(object? sender, EventArgs e) => DonePoo.SetPressed(true);

	private void OnDoneReleased(object? sender, EventArgs e) => DonePoo.SetPressed(false);

	private void OnLittlePressed(object? sender, EventArgs e) => LittlePoo.SetPressed(true);

	private void OnLittleReleased(object? sender, EventArgs e) => LittlePoo.SetPressed(false);

	private void OnCelebrationShown(object? sender, CelebrationEffect effect) => Celebration.Show(effect);

	/// <summary>選んだら（キャラクターなら演出を見せてから）閉じる。</summary>
	private async Task CloseWhenChosenAsync()
	{
		await _sheet.Result;
		if (_sheet.CloseDelay > TimeSpan.Zero)
		{
			await Task.Delay(_sheet.CloseDelay);
		}
		await CloseAsync();
	}

	private void SlideIn()
	{
		var reduced = _motion.IsReduceMotionEnabled;
		if (reduced)
		{
			SetScrim(ScrimAlpha);
			return;
		}

		Card.TranslationY = Math.Max(Card.Height, Height);
		new Animation
		{
			{ 0, 1, new Animation(SetScrim, 0, ScrimAlpha) },
			{ 0, 1, new Animation(v => Card.TranslationY = v, Card.TranslationY, 0, Easing.CubicOut) },
		}.Commit(this, ScrimAnimation, 16, SlideMilliseconds, Easing.Linear, (_, _) =>
		{
			Card.TranslationY = 0;
			SetScrim(ScrimAlpha);
		});
	}

	private async Task CloseAsync()
	{
		if (_closing)
		{
			return;
		}

		_closing = true;
		this.AbortAnimation(ScrimAnimation);
		if (!_motion.IsReduceMotionEnabled)
		{
			var done = new TaskCompletionSource();
			var from = Card.TranslationY;
			var alpha = BackgroundColor?.Alpha ?? ScrimAlpha;
			new Animation
			{
				{ 0, 1, new Animation(SetScrim, alpha, 0) },
				{ 0, 1, new Animation(v => Card.TranslationY = v, from, Math.Max(Card.Height, 1), Easing.CubicIn) },
			}.Commit(this, ScrimAnimation, 16, SlideMilliseconds, Easing.Linear, (_, _) => done.TrySetResult());
			await done.Task;
		}

		try
		{
			if (Navigation.ModalStack.Contains(this))
			{
				await Navigation.PopModalAsync(animated: false);
			}
		}
		finally
		{
			_closed.TrySetResult();
		}
	}

	private void SetScrim(double alpha) => BackgroundColor = Color.FromRgba(0, 0, 0, alpha);
}
