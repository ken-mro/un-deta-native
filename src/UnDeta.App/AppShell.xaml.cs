namespace UnDeta.App;

public partial class AppShell : Shell
{
	/// <summary>バックアップ画面のルート（ホームの導線と催促の「バックアップする」から開く）。</summary>
	public const string BackupRoute = "backup";

	public AppShell()
	{
		InitializeComponent();
		// ページは DI から作る（MauiProgram で登録）
		Routing.RegisterRoute(BackupRoute, typeof(BackupPage));
	}
}
