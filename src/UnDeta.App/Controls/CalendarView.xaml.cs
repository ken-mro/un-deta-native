using System.ComponentModel;
using UnDeta.Core.Calendar;
using UnDeta.Core.Theme;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Controls;

/// <summary>
/// 月のカレンダー。BindingContext は <see cref="CalendarLabels"/>。マスの位置・文字・読み上げ・押せるかは
/// <see cref="CalendarLabels.Cells"/>、見た目は <see cref="CalendarCellAppearance"/>（どちらも Core）から決め、
/// ここは並べて色を当てるだけ。
/// </summary>
public partial class CalendarView : ContentView
{
	private const int DaysPerWeek = 7;

	private CalendarLabels? _labels;

	private readonly List<Label> _weekdayLabels = new(DaysPerWeek);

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

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		if (_labels is not null)
		{
			_labels.PropertyChanged -= OnLabelsChanged;
		}

		_labels = BindingContext as CalendarLabels;
		if (_labels is not null)
		{
			_labels.PropertyChanged += OnLabelsChanged;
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
			var button = new Button
			{
				Style = (Style)Application.Current!.Resources["CalendarDayButton"],
				Text = cell.Text,
				FontAttributes = look.IsBold ? FontAttributes.Bold : FontAttributes.None,
				BorderWidth = look.BorderWidth,
				Opacity = look.Opacity,
				Command = command,
				CommandParameter = cell.Day,
			};
			SetThemeColor(button, Button.TextColorProperty, look.Text);
			SetThemeColor(button, VisualElement.BackgroundColorProperty, look.Background);
			SetThemeColor(button, Button.BorderColorProperty, look.Border);
			SemanticProperties.SetDescription(button, cell.Description);

			// 今日の外枠（PWA 版の outline: 2px、outline-offset: 1px）。今日以外も同じ大きさの透明な枠で揃える
			var frame = new Border
			{
				Padding = new Thickness(1),
				StrokeThickness = CalendarCellAppearance.OutlineWidth,
				StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
				{
					CornerRadius = CalendarCellAppearance.CornerRadius + CalendarCellAppearance.OutlineWidth + 1,
				},
				BackgroundColor = Colors.Transparent,
				Content = button,
			};
			if (look.Outline is { } outline)
			{
				frame.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Theme(outline.LightKey)), new SolidColorBrush(Theme(outline.DarkKey)));
			}
			else
			{
				frame.Stroke = new SolidColorBrush(Colors.Transparent);
			}
			DayGrid.Add(frame, cell.Column, cell.Row);
		}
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

	private static Color Theme(string key) =>
		Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
			? color
			: Colors.Transparent;
}
