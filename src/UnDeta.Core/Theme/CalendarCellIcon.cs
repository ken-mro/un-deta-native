using UnDeta.Core.Characters;
using UnDeta.Core.Records;

namespace UnDeta.Core.Theme;

/// <summary>
/// カレンダーのマスに出すキャラクター（オーナー承認済みの SPEC 追記: 記録がある日は日付の数字の下にホームと同じキャラクターを小さく出す。
/// 「出た」は大きめ、「ちょっと出た」は小さめ。塗り分けは残し、マスの外枠・押せる範囲は変えない）。
/// 見た目だけで、押す操作・読み上げはマスのボタンが持つ（読み上げにはすでに状態が入っている）。
/// </summary>
/// <param name="Character">ホームのキャラクター（「出た」は <see cref="PooCharacter.Large"/>、「ちょっと出た」は <see cref="PooCharacter.Mini"/>）。</param>
/// <param name="Height">描く高さ。幅は縦横比から <see cref="Width"/>。</param>
/// <param name="Body">体の色（「出た」のマスは強調色の塗りなので反転させる）。</param>
/// <param name="Face">顔の色。</param>
public sealed record CalendarCellIcon(PooCharacter Character, double Height, ThemeColor Body, ThemeColor Face)
{
    /// <summary>「出た」のキャラクターの高さ。</summary>
    public const double DoneHeight = 20;

    /// <summary>「ちょっと出た」のキャラクターの高さ。</summary>
    public const double LittleHeight = 13;

    /// <summary>
    /// キャラクターの下端と押せる範囲の下端の間（押せる範囲の内側の余白 2 + 今日の外枠のぶん 3 + 見た目のマスの内側に 2）。
    /// </summary>
    public const double BottomInset = (CalendarCellAppearance.Gap / 2) + (CalendarCellAppearance.OutlineWidth + 1) + 2;

    /// <summary>
    /// 日付の数字の下にとっておく高さ（大きい方のキャラクター＋下の余白）。記録の有無で数字の位置が揃うよう、すべてのマスで同じにする。
    /// </summary>
    public const double ReservedHeight = DoneHeight + BottomInset;

    /// <summary>描く幅（キャラクターの縦横比を保つ）。</summary>
    public double Width => Height / Character.ViewBox.AspectRatio;

    /// <summary>状態と押せるかから決める。未記録・未来の日は null（出さない）。</summary>
    public static CalendarCellIcon? For(RecordStatus status, bool isEnabled)
    {
        if (!isEnabled)
        {
            return null;
        }

        return status switch
        {
            RecordStatus.Done => new(PooCharacter.Large, DoneHeight, AppPalette.AccentText, AppPalette.Accent),
            RecordStatus.Little => new(PooCharacter.Mini, LittleHeight, AppPalette.Accent, AppPalette.AccentText),
            _ => null,
        };
    }
}
