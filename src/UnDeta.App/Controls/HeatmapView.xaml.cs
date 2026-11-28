using System.ComponentModel;
using UnDeta.Core.Theme;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Controls;

/// <summary>
/// 1年（1月〜12月）ごとのヒートマップ。BindingContext は <see cref="HeatmapLabels"/>。マスの位置・状態は
/// <see cref="HeatmapLabels.Cells"/>、大きさ・色は <see cref="HeatmapCellAppearance"/>（どちらも Core）から決め、
/// ここは描くだけ。見るだけなので、グリッドは入力を受けない。
/// </summary>
public partial class HeatmapView : ContentView
{
	private readonly HeatmapDrawable _drawable = new();
	private HeatmapLabels? _labels;
	private readonly HeatmapScrollAnchor _scrollAnchor = new();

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

	public HeatmapView()
	{
		InitializeComponent();
		HeatmapInfoBubble.Anchor = HeatmapInfoButton;
		HeatmapGrid.Drawable = _drawable;
		// 回転・開閉・分割表示で見える幅が変わったら、最初の位置（今日の列／1月）からの距離を保ってずらし直す
		GridScroll.SizeChanged += (_, _) => KeepScrollPosition();
		GridScroll.Scrolled += OnGridScrolled;
	}

	protected override void OnHandlerChanged()
	{
		base.OnHandlerChanged();
		if (Application.Current is { } app)
		{
			// 色はライト／ダークで描き直す（GraphicsView は AppThemeBinding を使えないため）
			app.RequestedThemeChanged -= OnThemeChanged;
			if (Handler is not null)
			{
				app.RequestedThemeChanged += OnThemeChanged;
			}
		}
	}

	private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => HeatmapGrid.Invalidate();

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		if (_labels is not null)
		{
			_labels.PropertyChanged -= OnLabelsChanged;
		}

		_labels = BindingContext as HeatmapLabels;
		if (_labels is not null)
		{
			_labels.PropertyChanged += OnLabelsChanged;
		}
		_drawable.Labels = _labels;
		BuildLegend();
		HeatmapGrid.Invalidate();
		_scrollAnchor.Reset();
		KeepScrollPosition();
	}

	private void OnLabelsChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(HeatmapLabels.Cells) or null or "")
		{
			HeatmapGrid.Invalidate();
		}
		if (e.PropertyName is nameof(HeatmapLabels.Year) or null or "")
		{
			// 年を切り替えたら最初の位置（今年は今日が見える位置、過去の年は1月）から
			_scrollAnchor.Reset();
			Dispatcher.Dispatch(KeepScrollPosition);
		}
		else if (e.PropertyName is nameof(HeatmapLabels.ColumnCount) or nameof(HeatmapLabels.FocusColumn))
		{
			// 日付が変わって今日の列が移ったら、もう一度今日を見せる（HeatmapScrollAnchor が決める）
			Dispatcher.Dispatch(KeepScrollPosition);
		}
	}

	/// <summary>
	/// 最初は今年なら今日の列、過去の年なら1月を見せ、その後は見える幅・列が変わるたびに、ユーザーが選んだ位置（最初の位置からの距離）を保ってずらし直す。
	/// どこまでずらすかは <see cref="HeatmapScrollAnchor"/>（Core）が決める。
	/// </summary>
	private void KeepScrollPosition()
	{
		if (_labels is null || _scrollAnchor.Arrange(_labels.ColumnCount, GridScroll.Width, _labels.FocusColumn) is not { } offset)
		{
			return;
		}
		Dispatcher.Dispatch(async () => await GridScroll.ScrollToAsync(offset, 0, false));
	}

	private void OnGridScrolled(object? sender, ScrolledEventArgs e)
	{
		if (_labels is not null)
		{
			_scrollAnchor.Scrolled(_labels.ColumnCount, GridScroll.Width, e.ScrollX);
		}
	}

	private void BuildLegend()
	{
		LegendLayout.Children.Clear();
		if (_labels is null)
		{
			return;
		}

		foreach (var item in _labels.Legend)
		{
			var swatch = new BoxView
			{
				WidthRequest = HeatmapCellAppearance.CellSize,
				HeightRequest = HeatmapCellAppearance.CellSize,
				CornerRadius = HeatmapCellAppearance.CornerRadius,
				VerticalOptions = LayoutOptions.Center,
			};
			swatch.SetAppThemeColor(BoxView.ColorProperty, Theme(item.Color.LightKey), Theme(item.Color.DarkKey));
			AutomationProperties.SetIsInAccessibleTree(swatch, false);

			var text = new Label
			{
				Text = item.Text,
				Style = (Style)Application.Current!.Resources["Caption"],
				VerticalTextAlignment = TextAlignment.Center,
			};

			var entry = new HorizontalStackLayout
			{
				Spacing = 6,
				Margin = new Thickness(0, 2, 16, 2),
				Children = { swatch, text },
			};
			LegendLayout.Children.Add(entry);
		}
	}

	internal static Color Theme(string key) =>
		Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
			? color
			: Colors.Transparent;

	/// <summary>グリッドの描画（月の見出し・曜日・マス・今日の外枠）。</summary>
	private sealed class HeatmapDrawable : IDrawable
	{
		public HeatmapLabels? Labels { get; set; }

		public void Draw(ICanvas canvas, RectF dirtyRect)
		{
			if (Labels is not { } labels)
			{
				return;
			}

			var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
			Color Pick(ThemeColor c) => Theme(dark ? c.DarkKey : c.LightKey);

			const float cell = (float)HeatmapCellAppearance.CellSize;
			const float radius = (float)HeatmapCellAppearance.CornerRadius;

			// 月・曜日の見出し
			canvas.FontColor = Pick(HeatmapCellAppearance.LabelColor);
			canvas.FontSize = (float)HeatmapCellAppearance.LabelFontSize;
			foreach (var header in labels.MonthHeaders)
			{
				var (x, _) = HeatmapCellAppearance.CellOrigin(header.Column, 0);
				canvas.DrawString(header.Text, (float)x, (float)HeatmapCellAppearance.Padding,
					(float)HeatmapCellAppearance.MonthLabelMinWidth * 2, (float)HeatmapCellAppearance.MonthRowHeight,
					HorizontalAlignment.Left, VerticalAlignment.Center);
			}
			for (var row = 0; row < labels.WeekdayLabels.Count; row++)
			{
				var text = labels.WeekdayLabels[row];
				if (text.Length == 0)
				{
					continue;
				}
				var centerY = (float)HeatmapCellAppearance.RowCenterY(row);
				canvas.DrawString(text, (float)HeatmapCellAppearance.Padding, centerY - cell,
					(float)HeatmapCellAppearance.WeekdayColumnWidth, cell * 2,
					HorizontalAlignment.Left, VerticalAlignment.Center);
			}

			// マス（未来の日は薄く）
			HeatmapCell? today = null;
			foreach (var c in labels.Cells)
			{
				var (x, y) = HeatmapCellAppearance.CellOrigin(c.Column, c.Row);
				canvas.Alpha = (float)c.Opacity;
				canvas.FillColor = Pick(c.Color);
				canvas.FillRoundedRectangle((float)x, (float)y, cell, cell, radius);
				if (c.IsToday)
				{
					today = c;
				}
			}
			canvas.Alpha = 1;

			// 今日の外枠（outline: 2px、outline-offset: 1px）
			if (today is not null)
			{
				var (x, y) = HeatmapCellAppearance.CellOrigin(today.Column, today.Row);
				var width = (float)HeatmapCellAppearance.OutlineWidth;
				var inset = (float)HeatmapCellAppearance.OutlineOffset + (width / 2);
				canvas.StrokeColor = Pick(HeatmapCellAppearance.TodayOutline);
				canvas.StrokeSize = width;
				canvas.DrawRoundedRectangle((float)x - inset, (float)y - inset, cell + (inset * 2), cell + (inset * 2), radius + inset);
			}
		}
	}
}
