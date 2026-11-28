namespace UnDeta.Core.ViewModels;

/// <summary>
/// 2列の右の列のタブの文言（SPEC「折りたたみ端末・大画面・回転」）。App が resx から作って渡す。
/// </summary>
public sealed record HomeTabsTexts
{
    private readonly string _calendar = null!;
    private readonly string _history = null!;
    private readonly string _tabHint = null!;
    private readonly string _tabSelectedHint = null!;

    /// <summary>タブ「カレンダー」（カレンダーの欄の見出しと同じ）。</summary>
    public required string Calendar { get => _calendar; init => _calendar = NotNull(value); }

    /// <summary>タブ「これまでの記録」（ヒートマップの欄の見出しと同じ）。</summary>
    public required string History { get => _history; init => _history = NotNull(value); }

    /// <summary>選んでいないタブの読み上げのヒント（「タブ」）。</summary>
    public required string TabHint { get => _tabHint; init => _tabHint = NotNull(value); }

    /// <summary>選んでいるタブの読み上げのヒント（「タブ、選択中」）。</summary>
    public required string TabSelectedHint { get => _tabSelectedHint; init => _tabSelectedHint = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
