namespace UnDeta.Core.Services;

/// <summary>
/// <see cref="IDialogService.ChooseAsync"/> を OS のアクションシート（選ばれた文言を返す）で実装するための変換。
/// </summary>
public static class ActionSheetChoice
{
    /// <summary>破壊的な選択肢を分け出す（OS が目立たせて表示する）。ほかの選択肢は元の順のまま。</summary>
    public static ActionSheetButtons Split(IReadOnlyList<string> options, int? destructiveIndex)
    {
        ArgumentNullException.ThrowIfNull(options);
        CheckIndex(options, destructiveIndex);

        var buttons = new List<string>(options.Count);
        for (var i = 0; i < options.Count; i++)
        {
            if (i != destructiveIndex)
            {
                buttons.Add(options[i]);
            }
        }

        return new ActionSheetButtons(destructiveIndex is { } d ? options[d] : null, buttons);
    }

    /// <summary>
    /// アクションシートが返した文言を選択肢の添字に戻す。キャンセル・閉じた（null）・知らない文言は null。
    /// キャンセルと同じ文言は区別できないのでキャンセル扱い。同じ文言が複数あれば、破壊的な選択肢、次に先頭を優先する。
    /// </summary>
    public static int? IndexOf(IReadOnlyList<string> options, int? destructiveIndex, string cancel, string? selected)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(cancel);
        CheckIndex(options, destructiveIndex);

        if (selected is null || string.Equals(selected, cancel, StringComparison.Ordinal))
        {
            return null;
        }

        if (destructiveIndex is { } d && string.Equals(options[d], selected, StringComparison.Ordinal))
        {
            return d;
        }

        for (var i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i], selected, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return null;
    }

    private static void CheckIndex(IReadOnlyList<string> options, int? index)
    {
        if (index is { } i && (i < 0 || i >= options.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}

/// <summary>アクションシートに渡すボタン。</summary>
/// <param name="Destruction">破壊的な選択肢（なければ null）。</param>
/// <param name="Buttons">ほかの選択肢（元の順）。</param>
public sealed record ActionSheetButtons(string? Destruction, IReadOnlyList<string> Buttons);
