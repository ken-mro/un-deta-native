using UnDeta.Core.Legal;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// 「このアプリについて」。表示と操作は <see cref="AboutViewModel"/>（Core）にバインドし、
/// ここは規約・ポリシーの画面への移動とホームへ戻ることだけ。
/// </summary>
public partial class AboutPage : ContentPage
{
	private readonly AboutViewModel _viewModel;
	private bool _navigating;

	public AboutPage(AboutViewModel viewModel)
	{
		ArgumentNullException.ThrowIfNull(viewModel);

		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_viewModel.LegalDocumentRequested += OnLegalDocumentRequested;
	}

	protected override void OnDisappearing()
	{
		_viewModel.LegalDocumentRequested -= OnLegalDocumentRequested;
		base.OnDisappearing();
	}

	/// <summary>規約・ポリシーの表示画面へ（連打しても1つだけ開く）。</summary>
	private async void OnLegalDocumentRequested(object? sender, LegalDocument document) =>
		await NavigateAsync(AppShell.LegalRoute + "?" + LegalPage.DocumentQueryKey + "=" + LegalDocuments.RouteValue(document));

	/// <summary>戻るボタン: ホームへ。</summary>
	private async void OnBackClicked(object? sender, EventArgs e) => await NavigateAsync("..");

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
}
