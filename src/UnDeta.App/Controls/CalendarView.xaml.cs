using System.ComponentModel;
using UnDeta.Core.Calendar;
using UnDeta.Core.Layout;
using UnDeta.Core.Services;
using UnDeta.Core.Theme;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Controls;

/// <summary>
/// 月のカレンダー。BindingContext は <see cref="CalendarLabels"/>。マスの位置・文字・読み上げ・押せるかは
/// <see cref="CalendarLabels.Cells"/>、見た目は <see cref="CalendarCellAppearance"/>（どちらも Core）から決め、
/// ここは並べて色を当てるだけ。記録シートで記録して閉じたら（<see cref="CalendarViewModel.DayBumped"/>）そのマスを少し弾ませる
/// （OS の動きを減らす設定では弾ませない）。
/// </summary>
public partial class CalendarView : ContentView
{
	private const int DaysPerWeek = 7;
	private const string BumpAnimation = "bump";

	/// <summary>マスの弾み: 1 → 1.15 → 1 を 300ms。</summary>
	private const double BumpScale = 1.15;
	private const uint BumpMilliseconds = 300;

	private CalendarLabels? _labels;

	private readonly List<Label> _weekdayLabels = new(DaysPerWeek);

	private readonly Dictionary<DateOnly, View> _cellViews = [];

	private bool _fittingWeekdays;

	public CalendarView()
	{
		InitializeComponent();
		for (var i = 0; i < DaysPerWeek; i++)
		{
			WeekdayGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			DayGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		}

		// 文字サイズを大きくしたとき・幅が変わったとき、曜日が途中で折り返さないかを確かめ直す
		WeekdayGrid.SizeChanged += (_, _) => FitWeekdays();
	}

	/// <summary>OS のモーション設定（マスを弾ませるかの判断に使う）。未設定なら弾ませない。</summary>
	public IMotionPreferences? Motion { get; set; }

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		if (_labels is not null)
		{
			_labels.PropertyChanged -= OnLabelsChanged;
			_labels.Calendar.DayBumped -= OnDayBumped;
		}

		_labels = BindingContext as CalendarLabels;
		if (_labels is not null)
		{
			_labels.PropertyChanged += OnLabelsChanged;
			_labels.Calendar.DayBumped += OnDayBumped;
		}
		BuildWeekdays();
		BuildDays();
	}

	private void OnLabelsChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(CalendarLabels.Cells) or null or "")
		{
			BuildDays();
		}
	}

	/// <summary>記録シートを閉じた後、そのマスを少し弾ませる。表示中の月にないマス・動きを減らす設定では何もしない。</summary>
	private void OnDayBumped(object? sender, DateOnly date)
	{
		if (Motion is not { IsReduceMotionEnabled: false } || !_cellViews.TryGetValue(date, out var view))
		{
			return;
		}

		view.AbortAnimation(BumpAnimation);
		view.Scale = 1;
		view.ZIndex = 1; // 大きくなったときに隣のマスの下に隠れないように
		new Animation
		{
			{ 0, 0.4, new Animation(v => view.Scale = v, 1, BumpScale, Easing.CubicOut) },
			{ 0.4, 1, new Animation(v => view.Scale = v, BumpScale, 1, Easing.CubicInOut) },
		}.Commit(view, BumpAnimation, 16, BumpMilliseconds, Easing.Linear, (_, _) =>
		{
			view.Scale = 1;
			view.ZIndex = 0;
		});
	}

	private void BuildWeekdays()
	{
		WeekdayGrid.Children.Clear();
		_weekdayLabels.Clear();
		if (_labels is null)
		{
			return;
		}

		for (var i = 0; i < DaysPerWeek; i++)
		{
			var label = new Label
			{
				Text = _labels.WeekdayHeaders[i],
				Style = (Style)Application.Current!.Resources["Caption"],
				HorizontalTextAlignment = TextAlignment.Center,
			};
			WeekdayGrid.Add(label, i, 0);
			_weekdayLabels.Add(label);
		}

		FitWeekdays();
	}

	/// <summary>
	/// 曜日の見出しが列に収まらない（「Mon」が「Mo / n」になる）なら頭の1文字にそろえる。判断は Core の
	/// <see cref="WeekdayHeaderFit"/>、ここは実際の文字の幅を測って渡すだけ。
	/// </summary>
	private void FitWeekdays()
	{
		if (_fittingWeekdays || _labels is null || _weekdayLabels.Count != DaysPerWeek || WeekdayGrid.Width <= 0)
		{
			return;
		}

		_fittingWeekdays = true;
		try
		{
			var probe = _weekdayLabels[0];
			var current = probe.Text;
			var column = WeekdayHeaderFit.ColumnWidth(WeekdayGrid.Width, WeekdayGrid.ColumnSpacing, DaysPerWeek);
			var chosen = WeekdayHeaderFit.Choose(_labels.WeekdayHeaders, column, text =>
			{
				probe.Text = text;
				return probe.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
			});
			probe.Text = current;
			for (var i = 0; i < DaysPerWeek; i++)
			{
				if (_weekdayLabels[i].Text != chosen[i])
				{
					_weekdayLabels[i].Text = chosen[i];
				}
			}
		}
		finally
		{
			_fittingWeekdays = false;
		}
	}

	private void BuildDays()
	{
		DayGrid.Children.Clear();
		DayGrid.RowDefinitions.Clear();
		_cellViews.Clear();
		if (_labels is null)
		{
			return;
		}

		for (var row = 0; row < _labels.RowCount; row++)
		{
			DayGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
		}

		var command = _labels.Calendar.EditDayCommand;
		foreach (var cell in _labels.Cells)
		{
			var look = CalendarCellAppearance.For(cell.Status, cell.IsToday, cell.IsEnabled);

			// 見た目のマス（塗り・「ちょっと出た」の枠）。押せる範囲には含めるが、入力は受けない
			var fill = new Border
			{
				StrokeThickness = look.BorderWidth,
				StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = CalendarCellAppearance.CornerRadius },
				InputTransparent = true,
			};
			SetThemeColor(fill, VisualElement.BackgroundColorProperty, look.Background);
			SetThemeBrush(fill, Border.StrokeProperty, look.Border);

			// 今日の外枠（PWA 版の outline: 2px、outline-offset: 1px）。今日以外も同じ大きさの透明な枠で揃える。
			// 押せる範囲（マス全体）の内側に VisualInset 離して描き、両隣で PWA 版の gap 4 に見せる
			var frame = new Border
			{
				Margin = new Thickness(CalendarTapTarget.VisualInset),
				Padding = new Thickness(1),
				StrokeThickness = CalendarCellAppearance.OutlineWidth,
				StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
				{
					CornerRadius = CalendarCellAppearance.CornerRadius + CalendarCellAppearance.OutlineWidth + 1,
				},
				BackgroundColor = Colors.Transparent,
				Content = fill,
				InputTransparent = true,
			};
			SetThemeBrush(frame, Border.StrokeProperty, look.Outline);

			// 押せる範囲はマス全体（すき間・外枠のぶんも含む。CalendarTapTarget）。ボタンは透明で、文字と読み上げだけを持つ
			var button = new Button
			{
				Style = (Style)Application.Current!.Resources["CalendarDayButton"],
				Text = cell.Text,
				FontAttributes = look.IsBold ? FontAttributes.Bold : FontAttributes.None,
				BorderWidth = 0,
				BackgroundColor = Colors.Transparent,
				MinimumHeightRequest = CalendarTapTarget.TapHeight,
				// 数字の下にキャラクターのぶんをとっておく（記録の有無で数字の位置が揃うよう、すべてのマスで同じ）。
				// 文字サイズを大きくするとボタン（行）が伸び、キャラクターは下端に付いたまま重ならない
				Padding = new Thickness(0, 0, 0, CalendarCellIcon.ReservedHeight),
				Command = command,
				CommandParameter = cell.Day,
			};
			SetThemeColor(button, Button.TextColorProperty, look.Text);
			SemanticProperties.SetDescription(button, cell.Description);

			var cellView = new Grid { Opacity = look.Opacity };
			cellView.Add(frame);
			if (CreateIcon(cell) is { } icon)
			{
				cellView.Add(icon);
			}
			cellView.Add(button);
			DayGrid.Add(cellView, cell.Column, cell.Row);
			_cellViews[cell.Day.DateOnly] = cellView;
		}
	}

	/// <summary>
	/// 記録がある日の、数字の下の小さなキャラクター（大きさ・色は Core の <see cref="CalendarCellIcon"/>）。
	/// 見た目だけ（入力を受けず、読み上げの対象外。状態はボタンの読み上げに入っている）。
	/// </summary>
	private static View? CreateIcon(CalendarCell cell)
	{
		if (CalendarCellIcon.For(cell.Status, cell.IsEnabled) is not { } spec)
		{
			return null;
		}

		// 高さは幅から縦横比で決まる（PooView）
		var icon = new PooView { Character = spec.Character, WidthRequest = spec.Width };
		icon.SetAppThemeColor(PooView.BodyColorProperty, Theme(spec.Body.LightKey), Theme(spec.Body.DarkKey));
		icon.SetAppThemeColor(PooView.FaceColorProperty, Theme(spec.Face.LightKey), Theme(spec.Face.DarkKey));

		// 下の余白は包む側の Padding でとる（PooView に Margin を付けると、その分だけ縦につぶれて描かれる）
		var holder = new ContentView
		{
			Content = icon,
			Padding = new Thickness(0, 0, 0, CalendarCellIcon.BottomInset),
			HorizontalOptions = LayoutOptions.Center,
			VerticalOptions = LayoutOptions.End,
			InputTransparent = true,
		};
		AutomationProperties.SetIsInAccessibleTree(holder, false);
		return holder;
	}

	private static void SetThemeColor(BindableObject target, BindableProperty property, ThemeColor? color)
	{
		if (color is null)
		{
			target.SetValue(property, Colors.Transparent);
		}
		else
		{
			target.SetAppThemeColor(property, Theme(color.LightKey), Theme(color.DarkKey));
		}
	}

	private static void SetThemeBrush(BindableObject target, BindableProperty property, ThemeColor? color)
	{
		if (color is null)
		{
			target.SetValue(property, new SolidColorBrush(Colors.Transparent));
		}
		else
		{
			target.SetAppTheme<Brush>(property, new SolidColorBrush(Theme(color.LightKey)), new SolidColorBrush(Theme(color.DarkKey)));
		}
	}

	private static Color Theme(string key) =>
		Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
			? color
			: Colors.Transparent;
}
