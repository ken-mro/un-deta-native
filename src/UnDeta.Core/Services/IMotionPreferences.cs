namespace UnDeta.Core.Services;

/// <summary>
/// OS のモーション設定。iOS の「視差効果を減らす」、Android の「アニメーションを削除」。
/// 有効なら押下時の演出を控えめにする（SPEC「ホーム」）。
/// </summary>
public interface IMotionPreferences
{
    /// <summary>動きを減らす設定が有効か。設定は実行中に変わりうるので、演出のたびに読む。</summary>
    bool IsReduceMotionEnabled { get; }
}
