using Microsoft.Extensions.Logging;
using UnDeta.App.Services;
using UnDeta.Core.Backup;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.Services;
using UnDeta.Core.Startup;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		AddServices(builder.Services);
		RestrictWebView();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}

	/// <summary>
	/// DI の組み立て。ここでは生成の方法を登録するだけで、DB には触れない
	/// （DB の初期化は App の起動後に <see cref="AppSession.StartAsync"/> がバックグラウンドで行う）。
	/// </summary>
	private static void AddServices(IServiceCollection services)
	{
		// OS の機能
		services.AddSingleton<IClock, SystemClock>();
		services.AddSingleton<IDialogService, MauiDialogService>();
		services.AddSingleton<IFileShareService, MauiFileShareService>();
		services.AddSingleton<IFilePickerService, MauiFilePickerService>();
		services.AddSingleton<ILauncherService, MauiLauncherService>();
		services.AddSingleton<IMotionPreferences, MotionPreferences>();
		services.AddSingleton<IAppInfoService, MauiAppInfoService>();
		services.AddSingleton<IDaySheetService, MauiDaySheetService>();

		// データ（FileSystem.AppDataDirectory/undeta.db3）とバックアップ
		services.AddSingleton(sp => new RecordRepository(
			AppPaths.DatabasePath(FileSystem.AppDataDirectory), sp.GetRequiredService<IClock>()));
		services.AddSingleton(sp => new BackupExporter(
			sp.GetRequiredService<RecordRepository>(),
			sp.GetRequiredService<IClock>(),
			sp.GetRequiredService<IAppInfoService>().DisplayVersion));
		services.AddSingleton(sp => new BackupRestorer(
			sp.GetRequiredService<RecordRepository>(),
			sp.GetRequiredService<BackupExporter>(),
			FileSystem.AppDataDirectory));

		// ViewModel（画面どうしで状態を共有するので1つずつ）
		services.AddSingleton<HomeViewModel>();
		services.AddSingleton(sp => new HomeLabels(sp.GetRequiredService<HomeViewModel>(), LocalizedTexts.Home()));
		// 2列の右の列のタブ（選んだタブをサイズの変化・ページの作り直しでも保つ）
		services.AddSingleton(sp => new HomeTabsViewModel(LocalizedTexts.HomeTabs()));
		services.AddSingleton(sp => new CalendarViewModel(
			sp.GetRequiredService<RecordRepository>(),
			sp.GetRequiredService<IClock>(),
			sp.GetRequiredService<IDaySheetService>(),
			sp.GetRequiredService<IMotionPreferences>(),
			LocalizedTexts.Calendar()));
		services.AddSingleton(sp => new CalendarLabels(sp.GetRequiredService<CalendarViewModel>(), LocalizedTexts.CalendarView()));
		services.AddSingleton(sp => new HeatmapViewModel(
			sp.GetRequiredService<RecordRepository>(),
			sp.GetRequiredService<IClock>(),
			LocalizedTexts.Heatmap()));
		services.AddSingleton(sp => new HeatmapLabels(sp.GetRequiredService<HeatmapViewModel>(), LocalizedTexts.HeatmapSection()));
		services.AddSingleton(sp => new BackupViewModel(
			sp.GetRequiredService<RecordRepository>(),
			sp.GetRequiredService<IClock>(),
			sp.GetRequiredService<BackupExporter>(),
			sp.GetRequiredService<BackupRestorer>(),
			sp.GetRequiredService<IFileShareService>(),
			sp.GetRequiredService<IFilePickerService>(),
			sp.GetRequiredService<IDialogService>(),
			FileSystem.CacheDirectory,
			LocalizedTexts.Backup()));
		services.AddSingleton(sp => new BackupLabels(sp.GetRequiredService<BackupViewModel>(), LocalizedTexts.BackupSection()));
		services.AddSingleton(sp => new AboutViewModel(
			sp.GetRequiredService<IAppInfoService>(),
			sp.GetRequiredService<ILauncherService>(),
			sp.GetRequiredService<IDialogService>(),
			LocalizedTexts.About()));
		services.AddTransient(sp => new LegalPageViewModel(
			sp.GetRequiredService<ILauncherService>(),
			sp.GetRequiredService<IDialogService>(),
			LocalizedTexts.About()));
		services.AddSingleton(sp => new AppSession(
			sp.GetRequiredService<RecordRepository>(),
			FileSystem.CacheDirectory,
			sp.GetRequiredService<HomeViewModel>(),
			sp.GetRequiredService<CalendarViewModel>(),
			sp.GetRequiredService<HeatmapViewModel>(),
			sp.GetRequiredService<BackupViewModel>()));

		// 画面
		services.AddSingleton<AppShell>();
		services.AddTransient<MainPage>();
		services.AddTransient<BackupPage>();
		services.AddTransient<AboutPage>();
		services.AddTransient<LegalPage>();
	}

	/// <summary>
	/// アプリ内の WebView（規約・ポリシーの表示だけ）を同梱 HTML の表示に絞る。
	/// 遷移は LegalPage が止め、HTML 側も CSP で外部の読み込み・スクリプトを止めている。
	/// Android ではさらにスクリプト・ネットワークからの読み込み・ファイル／コンテンツへのアクセスを切る。
	/// </summary>
	private static void RestrictWebView()
	{
#if ANDROID
		Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("UnDetaLocalOnly", (handler, _) =>
		{
			var settings = handler.PlatformView.Settings;
			settings.JavaScriptEnabled = false;
			settings.BlockNetworkLoads = true;
			settings.AllowFileAccess = false;
			settings.AllowContentAccess = false;
			settings.SetGeolocationEnabled(false);
		});
#endif
	}
}
