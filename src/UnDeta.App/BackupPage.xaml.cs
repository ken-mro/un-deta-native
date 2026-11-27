using UnDeta.Core.Startup;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// バックアップ画面。表示と操作は <see cref="BackupLabels"/> と <see cref="BackupViewModel"/>（Core）にバインドし、
/// ここは表示時の読み直しとホームへ戻ることだけ。
/// </summary>
public partial class BackupPage : ContentPage
{
	private readonly AppSession _session;
	private bool _goingBack;

	public BackupPage(BackupLabels labels, AppSession session)
	{
		ArgumentNullException.ThrowIfNull(labels);
		ArgumentNullException.ThrowIfNull(session);

		InitializeComponent();
		_session = session;
		BindingContext = labels;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		// 初期化前は何もしない（初期化が終わると AppSession が全画面を読み込む）
		_session.RefreshAll();
	}

	/// <summary>戻るボタン: ホームへ（連打しても1回だけ戻る）。</summary>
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
