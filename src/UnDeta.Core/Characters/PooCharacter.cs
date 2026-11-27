namespace UnDeta.Core.Characters;

/// <summary>
/// ホームのボタンのキャラクター（SPEC「機能」1: PWA 版 index.html の SVG を移植）。
/// 形は PWA 版と1対1（テストで固定）。色は画面側が配色（体＝Accent、顔＝AccentText、つや＝白 22%）で塗る。
/// </summary>
public sealed class PooCharacter
{
    private PooCharacter(
        CharacterViewBox viewBox,
        CharacterShape[] body,
        CharacterShape[] shine,
        CharacterShape[] face,
        double faceStrokeWidth)
    {
        ViewBox = viewBox;
        Body = Array.AsReadOnly(body);
        Shine = Array.AsReadOnly(shine);
        Face = Array.AsReadOnly(face);
        FaceStrokeWidth = faceStrokeWidth;
    }

    /// <summary>「出た」ボタンの大きなキャラクター（アイコンと同じ形）。</summary>
    public static PooCharacter Large { get; } = new(
        new CharacterViewBox(112, 76, 288, 334),
        [
            new CharacterRoundRect(128, 300, 256, 96, 48),
            new CharacterRoundRect(164, 222, 184, 90, 45),
            new CharacterRoundRect(200, 156, 112, 76, 38),
            new CharacterPath("M212 180Q220 120 262 92Q252 118 270 132Q300 150 300 180Z", strokeOnly: false),
        ],
        [
            new CharacterRoundRect(150, 314, 70, 14, 7),
            new CharacterRoundRect(184, 236, 50, 12, 6),
            new CharacterRoundRect(218, 170, 30, 10, 5),
        ],
        [
            new CharacterCircle(218, 334, 13),
            new CharacterCircle(294, 334, 13),
            new CharacterPath("M232 362q24 20 48 0", strokeOnly: true),
        ],
        faceStrokeWidth: 10);

    /// <summary>「ちょっと出た」ボタンの小さなキャラクター。</summary>
    public static PooCharacter Mini { get; } = new(
        new CharacterViewBox(0, 2, 64, 50),
        [
            new CharacterRoundRect(6, 22, 52, 26, 13),
            new CharacterPath("M19 30Q21 18 33 9Q31 16 36 19Q44 23 45 30Z", strokeOnly: false),
        ],
        [],
        [
            new CharacterCircle(24, 34, 3),
            new CharacterCircle(40, 34, 3),
        ],
        faceStrokeWidth: 0);

    public CharacterViewBox ViewBox { get; }

    /// <summary>体（強調色で塗る）。</summary>
    public IReadOnlyList<CharacterShape> Body { get; }

    /// <summary>つや（白・不透明度 22%）。</summary>
    public IReadOnlyList<CharacterShape> Shine { get; }

    /// <summary>顔（強調色の上の文字色で塗る。線だけのパスは <see cref="FaceStrokeWidth"/> の丸い線）。</summary>
    public IReadOnlyList<CharacterShape> Face { get; }

    /// <summary>顔の線の太さ（ViewBox の単位）。</summary>
    public double FaceStrokeWidth { get; }

    /// <summary>つやの不透明度（PWA 版の .poo-shine）。</summary>
    public const float ShineOpacity = 0.22f;
}
