using UnDeta.Core.Startup;

namespace UnDeta.App;

public partial class App : Application
{
	private readonly AppShell _shell;
	private readonly AppSession _session;

	public App(AppShell shell, AppSession session)
	{
		InitializeComponent();
		_shell = shell;
		_session = session;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(_shell);
	}

	/// <summary>
	/// 起動後に DB の初期化をバックグラウンドで始める（画面の表示を待たせない）。
	/// 初期化の失敗は例外にならず、各画面が保存の失敗を表示する。
	/// </summary>
	protected override async void OnStart()
	{
		base.OnStart();
		await _session.StartAsync();
	}
}
