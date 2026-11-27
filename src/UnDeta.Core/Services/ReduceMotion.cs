namespace UnDeta.Core.Services;

/// <summary>OS のモーション設定の値から「動きを減らす」かを判定する（SPEC「機能」1）。</summary>
public static class ReduceMotion
{
    /// <summary>
    /// Android の <c>Settings.Global.ANIMATOR_DURATION_SCALE</c>。「アニメーションを削除」で 0 になる。
    /// 0 以下なら true、読めない値（NaN・無限大）は通常の演出として false。
    /// </summary>
    public static bool FromAndroidAnimatorScale(float animatorDurationScale) =>
        float.IsFinite(animatorDurationScale) && animatorDurationScale <= 0f;
}
