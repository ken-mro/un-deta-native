using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Services;

/// <summary>
/// Android の「アニメーションを削除」の判定（SPEC「機能」1）。
/// 設定は <c>Settings.Global.ANIMATOR_DURATION_SCALE</c> が 0 になる。読めないとき（既定 1）は通常の演出。
/// </summary>
public sealed class ReduceMotionTests
{
    [Theory]
    [InlineData(0f, true)]
    [InlineData(-0f, true)]
    [InlineData(-1f, true)]
    [InlineData(0.5f, false)]
    [InlineData(1f, false)]
    [InlineData(10f, false)]
    public void FromAndroidAnimatorScale(float scale, bool expected)
    {
        Assert.Equal(expected, ReduceMotion.FromAndroidAnimatorScale(scale));
    }

    [Fact]
    public void FromAndroidAnimatorScale_UnreadableValue_IsNormalMotion()
    {
        Assert.False(ReduceMotion.FromAndroidAnimatorScale(float.NaN));
        Assert.False(ReduceMotion.FromAndroidAnimatorScale(float.PositiveInfinity));
    }
}
