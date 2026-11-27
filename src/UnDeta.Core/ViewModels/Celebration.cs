namespace UnDeta.Core.ViewModels;

/// <summary>押下時の演出の種類（「すっきり！」／「ちょっとすっきり」）。</summary>
public enum CelebrationKind
{
    /// <summary>「出た」を押した</summary>
    Done,

    /// <summary>「ちょっと出た」を押した</summary>
    Little,
}

/// <summary>演出の強さ。OS の動きを減らす設定が有効なら控えめにする（SPEC「ホーム」）。</summary>
public enum CelebrationStyle
{
    /// <summary>通常の演出</summary>
    Normal,

    /// <summary>控えめの演出（大きな動きをしない）</summary>
    Reduced,
}

/// <summary>画面に出す演出。</summary>
public sealed record Celebration(CelebrationKind Kind, CelebrationStyle Style);
