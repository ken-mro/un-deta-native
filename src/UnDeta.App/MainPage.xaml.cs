using UnDeta.Core.Startup;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

/// <summary>
/// ホーム。表示と操作は <see cref="HomeLabels"/>（Core）にバインドし、ここは押している間の見た目と表示時の読み直しだけ。
/// </summary>
public partial class MainPage : ContentPage
{
	private readonly AppSession _session;

	public MainPage(HomeLabels labels, AppSession session)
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

	private void OnDonePressed(object? sender, EventArgs e) => DonePoo.SetPressed(true);

	private void OnDoneReleased(object? sender, EventArgs e) => DonePoo.SetPressed(false);

	private void OnLittlePressed(object? sender, EventArgs e) => LittlePoo.SetPressed(true);

	private void OnLittleReleased(object? sender, EventArgs e) => LittlePoo.SetPressed(false);
}
