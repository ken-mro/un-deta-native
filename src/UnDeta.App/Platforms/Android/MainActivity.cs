using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;
using UnDeta.Core.Theme;

namespace UnDeta.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // アプリごとの言語を変えると Activity が作り直されるので、ここでも構成の言語を反映してから画面を作る
        MainApplication.ApplyConfiguredCulture(this);
        base.OnCreate(savedInstanceState);
        ApplySystemBarAppearance(Resources?.Configuration);
    }

    // UiMode は ConfigurationChanges に含めているので、ライト／ダークの切り替えでは作り直されずここが呼ばれる
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplySystemBarAppearance(newConfig);
    }

    // 背景（PWA 版の配色）に合わせて、ステータスバー・ナビゲーションバーのアイコンの明暗を切り替える
    private void ApplySystemBarAppearance(Configuration? config)
    {
        if (Window is null || config is null)
        {
            return;
        }

        var isDark = (config.UiMode & UiMode.NightMask) == UiMode.NightYes;
        var useDarkIcons = AppPalette.UseDarkSystemBarIcons(isDark);
        var controller = WindowCompat.GetInsetsController(Window, Window.DecorView);
        controller.AppearanceLightStatusBars = useDarkIcons;
        controller.AppearanceLightNavigationBars = useDarkIcons;
    }
}
