using System.Globalization;
using UnDeta.Core.Formatting;
using UnDeta.Core.Legal;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// 規約・ポリシーの表示。どの文書かは遷移のクエリ（<see cref="DocumentQueryKey"/>）で受け取り、
/// 読み込みと遷移の判定は <see cref="LegalPageViewModel"/>（Core）が行う。ここは WebView への受け渡しだけ。
/// </summary>
public partial class LegalPage : ContentPage, IQueryAttributable
{
	/// <summary>遷移のクエリのキー（値は <see cref="LegalDocuments.RouteValue"/>）。</summary>
	public const string DocumentQueryKey = "doc";

	private readonly LegalPageViewModel _viewModel;
	private bool _goingBack;

	public LegalPage(LegalPageViewModel viewModel)
	{
		ArgumentNullException.ThrowIfNull(viewModel);

		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	public async void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		ArgumentNullException.ThrowIfNull(query);

		// 決まった値以外は利用規約を出す（クエリは自分で組み立てたものだけだが、念のため）
		var value = query.TryGetValue(DocumentQueryKey, out var raw) ? raw as string : null;
		var document = LegalDocuments.TryParseRouteValue(value, out var parsed) ? parsed : LegalDocument.Terms;

		await _viewModel.LoadAsync(
			document,
			DisplayFormat.LanguageOf(CultureInfo.CurrentUICulture),
			FileSystem.Current.OpenAppPackageFileAsync);

		// URL ではなく文字列を渡す（BaseUrl も指定しない）。遷移は OnNavigating で止める
		DocumentView.Source = _viewModel.Html is { } html ? new HtmlWebViewSource { Html = html } : null;
	}

	private void OnNavigating(object? sender, WebNavigatingEventArgs e) =>
		e.Cancel = _viewModel.OnNavigating(e.Url);

	private void OnNavigated(object? sender, WebNavigatedEventArgs e)
	{
		if (e.Result == WebNavigationResult.Success)
		{
			_viewModel.MarkDocumentLoaded();
		}
	}

	/// <summary>戻るボタン: 「このアプリについて」へ（連打しても1回だけ戻る）。</summary>
	private async void OnBackClicked(object? sender, EventArgs e)
	{
		if (_goingBack || Shell.Current is not { } shell)
		{
			return;
		}

		_goingBack = true;
		try
		{
			await shell.GoToAsync("..");
		}
		finally
		{
			_goingBack = false;
		}
	}
}
