using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

/// <summary>テスト用のモーション設定。既定は「動きを減らす」が無効。</summary>
public sealed class FakeMotionPreferences : IMotionPreferences
{
    public bool IsReduceMotionEnabled { get; set; }
}
