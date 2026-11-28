using Android.App;
using Android.Runtime;
using UnDeta.Core.Formatting;

namespace UnDeta.App;

[Application]
public class MainApplication : MauiApplication
{
	public MainApplication(IntPtr handle, JniHandleOwnership ownership)
		: base(handle, ownership)
	{
	}

	public override void OnCreate()
	{
		// Android 13 以降の「アプリごとの言語」は .NET のカルチャに反映されないので、画面を作る前に構成の言語を反映する
		ApplyConfiguredCulture(this);
		base.OnCreate();
	}

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	internal static void ApplyConfiguredCulture(Android.Content.Context context)
	{
		if (AppCulture.Resolve(PerAppLanguageTag(context), SystemLanguageTag(context)) is { } culture)
		{
			AppCulture.Apply(culture);
		}
	}

	// Android 13 以降の「アプリごとの言語」。未設定なら null
	private static string? PerAppLanguageTag(Android.Content.Context context)
	{
		if (!OperatingSystem.IsAndroidVersionAtLeast(33))
		{
			return null;
		}

		var manager = context.GetSystemService(Java.Lang.Class.FromType(typeof(LocaleManager))) as LocaleManager;
		var locales = manager?.ApplicationLocales;
		return locales is { IsEmpty: false } ? locales.Get(0)?.ToLanguageTag() : null;
	}

	private static string? SystemLanguageTag(Android.Content.Context context)
	{
		var locales = context.Resources?.Configuration?.Locales;
		return locales is { IsEmpty: false } ? locales.Get(0)?.ToLanguageTag() : null;
	}
}
