namespace UnDeta.Core.ViewModels;

/// <summary>
/// ヒートマップの読み上げ用の文言（SPEC「機能」5: 「YYYY年に『出た』日: N日（ちょっと M日）」）。
/// 文言・単数／複数の書き分けは App 側が resx から作って渡す（Core の ViewModel は表示文字列を直書きしない）。
/// </summary>
public sealed record HeatmapTexts
{
    /// <param name="summary">表示中の年・「出た」の日数・「ちょっと出た」の日数から、まとめの読み上げ文を作る。</param>
    public HeatmapTexts(Func<int, int, int, string> summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        Summary = summary;
    }

    /// <summary>表示中の年・「出た」の日数・「ちょっと出た」の日数から、まとめの読み上げ文を作る。</summary>
    public Func<int, int, int, string> Summary { get; }
}
