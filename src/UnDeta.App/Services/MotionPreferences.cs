using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>
/// OS のモーション設定。iOS は「視差効果を減らす」、Android は「アニメーションを削除」（ANIMATOR_DURATION_SCALE が 0）。
/// 設定は実行中に変わりうるので、読むたびに OS に問い合わせる。
/// </summary>
public sealed class MotionPreferences : IMotionPreferences
{
    public bool IsReduceMotionEnabled
    {
        get
        {
#if IOS
            return UIKit.UIAccessibility.IsReduceMotionEnabled;
#elif ANDROID
            var resolver = Platform.AppContext.ContentResolver;
            if (resolver is null)
            {
                return false;
            }

            var scale = Android.Provider.Settings.Global.GetFloat(
                resolver, Android.Provider.Settings.Global.AnimatorDurationScale, 1f);
            return ReduceMotion.FromAndroidAnimatorScale(scale);
#else
            return false;
#endif
        }
    }
}
