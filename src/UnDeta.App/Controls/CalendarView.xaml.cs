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
/// ここは並べて色を当てるだけ。記録シートで記録して閉じたら・まとめて記録でマスが変わったら（<see cref="CalendarViewModel.DayBumped"/>）
/// そのマスを少し弾ませる（OS の動きを減らす設定では弾ませない）。まとめて記録中は <see cref="CalendarPaintSurface"/> の
/// 指の位置を <see cref="CalendarLabels.CellAt"/> でマスにして、<see cref="CalendarViewModel"/> のなぞりの操作に渡す。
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

	private readonly List<DayCell> _dayCells = [];

	/// <summary>いま並べているマスの月（同じ月なら作り直さずに更新する）。</summary>
	private string? _builtMonth;

	/// <summary>まとめて記録で、マスの外から指を置いた（最初にマスに入ったところでなぞりを始める）。</summary>
	private bool _strokePending;

	private bool _fittingWeekdays;

	/// <summary>
	/// カードの見出しの文字を出すか（2列ではタブの名前と同じなので出さない。<see cref="UnDeta.Core.Layout.HomeLayoutPlan.ShowSectionHeadings"/>）。
	/// 出さないときは ⓘ をカードの右上に寄せる。
	/// </summary>
	public bool ShowHeading
	{
		get => SectionHeading.IsVisible;
		set
		{
			SectionHeading.IsVisible = value;
			HeadingRow.HorizontalOptions = value ? LayoutOptions.Start : LayoutOptions.End;
		}
	}

	public CalendarView()
	{
		InitializeComponent();
		// 狭くて「ちょっと出た」が折り返すなら、完了を2行目に回す（まとめて記録に入って幅が決まったとき・幅が変わったとき）
		BulkControlsGrid.SizeChanged += (_, _) => FitBulkControls();
		BulkInfoBubble.Anchor = BulkInfoButton;
		for (var i = 0; i < DaysPerWeek; i++)
		{
			WeekdayGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			DayGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		}

		// 文字サイズを大きくしたとき・幅が変わったとき、曜日が途中で折り返さないかを確かめ直す
		WeekdayGrid.SizeChanged += (_, _) => FitWeekdays();

		PaintSurface.StrokeStarted += OnStrokeStarted;
		PaintSurface.StrokeMoved += OnStrokeMoved;
		PaintSurface.StrokeEnded += OnStrokeEnded;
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
			_labels.Calendar.PropertyChanged -= OnCalendarChanged;
		}

		_labels = BindingContext as CalendarLabels;
		if (_labels is not null)
		{
			_labels.PropertyChanged += OnLabelsChanged;
			_labels.Calendar.DayBumped += OnDayBumped;
			_labels.Calendar.PropertyChanged += OnCalendarChanged;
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

	/// <summary>まとめて記録に入ったら、使い方を読み上げる（読み上げを使っていなければ何も起きない）。</summary>
	private void OnCalendarChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(CalendarViewModel.IsBulkMode) && _labels is { Calendar.IsBulkMode: true })
		{
			SemanticScreenReader.Announce(_labels.Texts.BulkInstruction);
		}
	}

	/// <summary>
	/// 記録シートを閉じた後・まとめて記録でマスが変わったとき、そのマスを少し弾ませる。表示中の月にないマス・動きを減らす設定では弾ませない。
	/// まとめて記録では、変わった後の状態を読み上げる（読み上げ中のダブルタップで記録・解除したことが分かるように）。
	/// </summary>
	private void OnDayBumped(object? sender, DateOnly date)
	{
		if (_labels is { Calendar.IsBulkMode: true } && _labels.Cells.FirstOrDefault(c => c.Day.DateOnly == date) is { } changed)
		{
			SemanticScreenReader.Announce(changed.Description);
		}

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

	private bool _finishOnSecondRow;

	/// <summary>「出た」「ちょっと出た」「完了」の並べ方を決め直す。判断は Core の <see cref="BulkControlsFit"/>、ここは文字の幅を測って並べ替えるだけ。</summary>
	private void FitBulkControls()
	{
		var width = BulkControlsGrid.Width;
		if (width <= 0)
		{
			return;
		}

		static double Need(Button button) => button.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
		var kind = Math.Max(Need(BulkDoneButton), Need(BulkLittleButton));
		var second = BulkControlsFit.FinishOnSecondRow(width, kind, Need(BulkFinishButton), BulkControlsGrid.ColumnSpacing);
		if (second == _finishOnSecondRow)
		{
			return;
		}

		_finishOnSecondRow = second;
		BulkControlsGrid.ColumnDefinitions = second
			? [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)]
			: [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
		BulkControlsGrid.RowDefinitions = second
			? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)]
			: [new RowDefinition(GridLength.Auto)];
		Grid.SetRow(BulkFinishButton, second ? 1 : 0);
		Grid.SetColumn(BulkFinishButton, second ? 0 : 2);
		Grid.SetColumnSpan(BulkFinishButton, second ? 2 : 1);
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

	/// <summary>
	/// マスを並べる。同じ月・同じ並びのままなら作り直さずに見た目と読み上げだけを更新する
	/// （まとめて記録でなぞっている間に、指の下のマスや弾んでいるマスを作り直さないため）。
	/// </summary>
	private void BuildDays()
	{
		if (_labels is null)
		{
			DayGrid.Children.Clear();
			DayGrid.RowDefinitions.Clear();
			_cellViews.Clear();
			_dayCells.Clear();
			_builtMonth = null;
			return;
		}

		var cells = _labels.Cells;
		if (_builtMonth == _labels.Calendar.MonthKey && _dayCells.Count == cells.Count
			&& DayGrid.RowDefinitions.Count == _labels.RowCount)
		{
			for (var i = 0; i < cells.Count; i++)
			{
				_dayCells[i].Apply(cells[i]);
			}
			return;
		}

		DayGrid.Children.Clear();
		DayGrid.RowDefinitions.Clear();
		_cellViews.Clear();
		_dayCells.Clear();
		_builtMonth = _labels.Calendar.MonthKey;
		for (var row = 0; row < _labels.RowCount; row++)
		{
			DayGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
		}

		var command = _labels.Calendar.EditDayCommand;
		foreach (var cell in cells)
		{
			var dayCell = new DayCell(command);
			dayCell.Apply(cell);
			DayGrid.Add(dayCell.Root, cell.Column, cell.Row);
			_cellViews[cell.Day.DateOnly] = dayCell.Root;
			_dayCells.Add(dayCell);
		}
	}

	// ---- まとめて記録: なぞる指の位置を Core に渡す（どのマスか・記録か解除かは Core が決める） ----

	private void OnStrokeStarted(object? sender, Point point)
	{
		if (DayAt(point) is { } date)
		{
			_labels!.Calendar.BeginBulkStroke(date);
		}
		else
		{
			// 空きマス・すき間から始めた場合も、なぞりは始める（最初に触れた過去の日で決まる）
			_strokePending = _labels?.Calendar.IsBulkMode == true;
		}
	}

	private void OnStrokeMoved(object? sender, Point point)
	{
		if (DayAt(point) is not { } date)
		{
			return;
		}

		var calendar = _labels!.Calendar;
		if (_strokePending)
		{
			_strokePending = false;
			calendar.BeginBulkStroke(date);
		}
		else
		{
			calendar.ContinueBulkStroke(date);
		}
	}

	private void OnStrokeEnded(object? sender, EventArgs e)
	{
		_strokePending = false;
		_labels?.Calendar.EndBulkStroke();
	}

	private DateOnly? DayAt(Point point) =>
		_labels?.CellAt(point.X, point.Y, DayGrid.Width, DayGrid.Height)?.Day.DateOnly;

	/// <summary>
	/// 1日分のマス: 今日の外枠（frame）＞塗り（fill）、数字の下のキャラクター、その上に透明なボタン（押せる範囲・文字・読み上げ）。
	/// </summary>
	private sealed class DayCell
	{
		private readonly Border _fill;
		private readonly Border _frame;
		private readonly Button _button;
		private View? _icon;
		private CalendarCellIcon? _iconSpec;

		public DayCell(System.Windows.Input.ICommand command)
		{
			// 見た目のマス（塗り・「ちょっと出た」の枠）。押せる範囲には含めるが、入力は受けない
			_fill = new Border
			{
				StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = CalendarCellAppearance.CornerRadius },
				InputTransparent = true,
			};

			// 今日の外枠（PWA 版の outline: 2px、outline-offset: 1px）。今日以外も同じ大きさの透明な枠で揃える。
			// 押せる範囲（マス全体）の内側に VisualInset 離して描き、両隣で PWA 版の gap 4 に見せる
			_frame = new Border
			{
				Margin = new Thickness(CalendarTapTarget.VisualInset),
				Padding = new Thickness(1),
				StrokeThickness = CalendarCellAppearance.OutlineWidth,
				StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
				{
					CornerRadius = CalendarCellAppearance.CornerRadius + CalendarCellAppearance.OutlineWidth + 1,
				},
				BackgroundColor = Colors.Transparent,
				Content = _fill,
				InputTransparent = true,
			};

			// 押せる範囲はマス全体（すき間・外枠のぶんも含む。CalendarTapTarget）。ボタンは透明で、文字と読み上げだけを持つ
			_button = new Button
			{
				Style = (Style)Application.Current!.Resources["CalendarDayButton"],
				BorderWidth = 0,
				BackgroundColor = Colors.Transparent,
				MinimumHeightRequest = CalendarTapTarget.TapHeight,
				// 数字の下にキャラクターのぶんをとっておく（記録の有無で数字の位置が揃うよう、すべてのマスで同じ）。
				// 文字サイズを大きくするとボタン（行）が伸び、キャラクターは下端に付いたまま重ならない
				Padding = new Thickness(0, 0, 0, CalendarCellIcon.ReservedHeight),
				Command = command,
			};

			Root = new Grid();
			Root.Add(_frame);
			Root.Add(_button);
		}

		public Grid Root { get; }

		/// <summary>そのマスの状態に合わせて、色・文字・読み上げ・キャラクターを当てる。</summary>
		public void Apply(CalendarCell cell)
		{
			var look = CalendarCellAppearance.For(cell.Status, cell.IsToday, cell.IsEnabled);
			Root.Opacity = look.Opacity;

			_fill.StrokeThickness = look.BorderWidth;
			SetThemeColor(_fill, VisualElement.BackgroundColorProperty, look.Background);
			SetThemeBrush(_fill, Border.StrokeProperty, look.Border);
			SetThemeBrush(_frame, Border.StrokeProperty, look.Outline);

			_button.Text = cell.Text;
			_button.FontAttributes = look.IsBold ? FontAttributes.Bold : FontAttributes.None;
			_button.CommandParameter = cell.Day;
			SetThemeColor(_button, Button.TextColorProperty, look.Text);
			SemanticProperties.SetDescription(_button, cell.Description);
			// まとめて記録中だけ、タップで何が起きるか（記録する／記録を消す）を読み上げる
			SemanticProperties.SetHint(_button, cell.Hint);

			var spec = CalendarCellIcon.For(cell.Status, cell.IsEnabled);
			if (spec == _iconSpec)
			{
				return;
			}

			if (_icon is not null)
			{
				Root.Remove(_icon);
				_icon = null;
			}
			_iconSpec = spec;
			if (spec is not null)
			{
				_icon = CreateIcon(spec);
				Root.Insert(1, _icon); // 外枠の上・ボタンの下
			}
		}
	}

	/// <summary>
	/// 記録がある日の、数字の下の小さなキャラクター（大きさ・色は Core の <see cref="CalendarCellIcon"/>）。
	/// 見た目だけ（入力を受けず、読み上げの対象外。状態はボタンの読み上げに入っている）。
	/// </summary>
	private static View CreateIcon(CalendarCellIcon spec)
	{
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
