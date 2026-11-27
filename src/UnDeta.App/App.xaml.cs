using UnDeta.Core.Startup;

namespace UnDeta.App;

/// <summary>
/// アプリの起動・復帰・中断。DB の初期化を始め、復帰時と、開いたまま日付が変わったときに表示を更新する
/// （SPEC: 日付の境界は端末のローカル時刻で判定し、日付が変わったとき・復帰時にも表示を更新する）。
/// 何をいつ読み直すかは <see cref="AppSession"/> が決め、ここはタイマーを回すだけ。
/// </summary>
public partial class App : Application
{
	private readonly AppShell _shell;
	private readonly AppSession _session;
	private IDispatcherTimer? _dateTimer;
	private bool _sleeping;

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
	/// 初期化の失敗は例外にならず、各画面が保存の失敗を表示する。終わったら日付の変化を見張り始める。
	/// </summary>
	protected override async void OnStart()
	{
		base.OnStart();
		await _session.StartAsync();
		if (!_sleeping)
		{
			StartDateWatch();
		}
	}

	/// <summary>復帰時: 各画面を今日の日付で読み直し、日付の変化の見張りを再開する。</summary>
	protected override void OnResume()
	{
		base.OnResume();
		_sleeping = false;
		_session.Resume();
		StartDateWatch();
	}

	/// <summary>中断時: バックグラウンドではタイマーを回さない（復帰時に読み直す）。</summary>
	protected override void OnSleep()
	{
		_sleeping = true;
		_dateTimer?.Stop();
		base.OnSleep();
	}

	private void StartDateWatch()
	{
		if (_dateTimer is null)
		{
			if (Dispatcher is not { } dispatcher)
			{
				return;
			}

			_dateTimer = dispatcher.CreateTimer();
			_dateTimer.IsRepeating = false;
			_dateTimer.Tick += OnDateTimerTick;
		}

		_dateTimer.Stop();
		_dateTimer.Interval = _session.NextDateCheckDelay;
		_dateTimer.Start();
	}

	private void OnDateTimerTick(object? sender, EventArgs e)
	{
		if (_sleeping)
		{
			return;
		}

		_session.RefreshIfDateChanged();
		StartDateWatch();
	}
}
