using System.ComponentModel;
using UnDeta.Core.Layout;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Controls;

/// <summary>
/// 説明の吹き出し。BindingContext は <see cref="InfoBubbleViewModel"/>。開いたら <see cref="Anchor"/>（ⓘ ボタン）の真下に、
/// <see cref="InfoBubblePlacement"/>（Core）が決めた位置・幅で出し、説明を読み上げる。親は <see cref="OverlayLayout"/>。
/// </summary>
public partial class InfoBubble : ContentView
{
	/// <summary>ⓘ の丸の下端から矢印の先までのすき間（押せる範囲 48 の中で丸は 24 なので、その差の分だけ上げる）。</summary>
	private const double AnchorInset = 10;

	private InfoBubbleViewModel? _bubble;
	private VisualElement? _host;

	public InfoBubble()
	{
		InitializeComponent();
	}

	/// <summary>吹き出しを出す基準（ⓘ ボタン）。</summary>
	public VisualElement? Anchor { get; set; }

	protected override void OnParentSet()
	{
		base.OnParentSet();
		if (_host is not null)
		{
			_host.SizeChanged -= OnHostSizeChanged;
		}

		_host = Parent as VisualElement;
		if (_host is not null)
		{
			_host.SizeChanged += OnHostSizeChanged;
		}
	}

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		if (_bubble is not null)
		{
			_bubble.Opened -= OnOpened;
			_bubble.PropertyChanged -= OnBubbleChanged;
		}

		_bubble = BindingContext as InfoBubbleViewModel;
		if (_bubble is not null)
		{
			_bubble.Opened += OnOpened;
			_bubble.PropertyChanged += OnBubbleChanged;
		}
	}

	private void OnOpened(object? sender, string text)
	{
		Place();
		SemanticScreenReader.Announce(text);
	}

	private void OnBubbleChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(InfoBubbleViewModel.IsOpen) && _bubble is { IsOpen: true })
		{
			Place();
		}
	}

	private void OnHostSizeChanged(object? sender, EventArgs e)
	{
		if (_bubble is { IsOpen: true })
		{
			Place();
		}
	}

	/// <summary>ⓘ の位置（親の中の座標）から、吹き出しの位置・幅・矢印の位置を当てる。</summary>
	private void Place()
	{
		if (_host is null || Anchor is null)
		{
			return;
		}

		var (x, y) = PositionIn(Anchor, _host);
		var placement = InfoBubblePlacement.For(_host.Width, x + (Anchor.Width / 2));
		WidthRequest = placement.Width;
		TranslationX = placement.Left;
		TranslationY = y + Anchor.Height - AnchorInset;
		Arrow.TranslationX = placement.ArrowLeft;
	}

	/// <summary><paramref name="view"/> の左上の、<paramref name="ancestor"/> の中での位置。</summary>
	private static (double X, double Y) PositionIn(VisualElement view, VisualElement ancestor)
	{
		double x = 0, y = 0;
		for (Element? e = view; e is VisualElement v && !ReferenceEquals(v, ancestor); e = e.Parent)
		{
			x += v.X + v.TranslationX;
			y += v.Y + v.TranslationY;
		}

		return (x, y);
	}

	/// <summary>吹き出しをタップしたら閉じる（下のマスなどには届かせない）。</summary>
	private void OnBubbleTapped(object? sender, TappedEventArgs e) => _bubble?.Close();
}
