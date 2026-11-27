using UnDeta.Core.Records;

namespace UnDeta.Core.Theme;

/// <summary>
/// カレンダーのマスの見た目（reference/pwa/styles.css の .cal-day と同じ）。色は <see cref="AppPalette"/> の色で、
/// null は塗り・枠なし。App はこれをそのままマスに当てる（判断は Core で持つ）。
/// </summary>
/// <param name="Background">塗り（null は透明）。</param>
/// <param name="Text">文字色。</param>
/// <param name="Border">内側の枠（「ちょっと出た」だけ）。</param>
/// <param name="BorderWidth">内側の枠の太さ。</param>
/// <param name="IsBold">太字か。</param>
/// <param name="Opacity">不透明度（未来の日は薄く）。</param>
/// <param name="Outline">外枠（今日だけ）。</param>
public sealed record CalendarCellAppearance(
    ThemeColor? Background,
    ThemeColor Text,
    ThemeColor? Border,
    double BorderWidth,
    bool IsBold,
    double Opacity,
    ThemeColor? Outline)
{
    /// <summary>マスの角丸（PWA 版の border-radius: 10px）。</summary>
    public const double CornerRadius = 10;

    /// <summary>マスの最小の高さ（iOS 44pt / Android 48dp 以上）。</summary>
    public const double MinimumHeight = 48;

    /// <summary>マスどうしのすき間（PWA 版の gap: 4px）。</summary>
    public const double Gap = 4;

    /// <summary>今日の外枠の太さ（PWA 版の outline: 2px）。</summary>
    public const double OutlineWidth = 2;

    /// <summary>状態・今日か・押せるかから見た目を決める。押せない（未来の）日は記録があっても押せない見た目。</summary>
    public static CalendarCellAppearance For(RecordStatus status, bool isToday, bool isEnabled)
    {
        var outline = isToday ? AppPalette.Text : null;
        if (!isEnabled)
        {
            return new(null, AppPalette.TextMuted, null, 0, false, 0.6, outline);
        }

        return status switch
        {
            RecordStatus.Done => new(AppPalette.Accent, AppPalette.AccentText, null, 0, true, 1.0, outline),
            RecordStatus.Little => new(AppPalette.LittleBg, AppPalette.LittleText, AppPalette.Accent, 2, true, 1.0, outline),
            _ => new(AppPalette.Secondary, AppPalette.SecondaryText, null, 0, false, 1.0, outline),
        };
    }
}
