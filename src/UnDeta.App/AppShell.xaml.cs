namespace UnDeta.App;

public partial class AppShell : Shell
{
	/// <summary>バックアップ画面のルート（ホームの導線と催促の「バックアップする」から開く）。</summary>
	public const string BackupRoute = "backup";

	/// <summary>「このアプリについて」のルート（ホームのいちばん下の導線から開く）。</summary>
	public const string AboutRoute = "about";

	/// <summary>規約・ポリシーの表示のルート（「このアプリについて」から <c>legal?doc=terms</c> のように開く）。</summary>
	public const string LegalRoute = "legal";

	public AppShell()
	{
		InitializeComponent();
		// ページは DI から作る（MauiProgram で登録）
		Routing.RegisterRoute(BackupRoute, typeof(BackupPage));
		Routing.RegisterRoute(AboutRoute, typeof(AboutPage));
		Routing.RegisterRoute(LegalRoute, typeof(LegalPage));
	}
}
