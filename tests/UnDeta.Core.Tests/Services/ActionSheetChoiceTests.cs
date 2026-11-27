using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Services;

/// <summary>
/// <see cref="IDialogService.ChooseAsync"/> の App 側の実装（OS のアクションシートは選ばれた文言を返す）で、
/// 破壊的な選択肢の分け方と、返ってきた文言から添字への戻し方。
/// </summary>
public sealed class ActionSheetChoiceTests
{
    private static readonly string[] Options = ["done", "little", "clear"];

    // ---- Split ----

    [Fact]
    public void Split_WithoutDestructive_KeepsAllButtonsInOrder()
    {
        var buttons = ActionSheetChoice.Split(Options, destructiveIndex: null);

        Assert.Null(buttons.Destruction);
        Assert.Equal(Options, buttons.Buttons);
    }

    [Fact]
    public void Split_WithDestructive_MovesItOut()
    {
        var buttons = ActionSheetChoice.Split(Options, destructiveIndex: 2);

        Assert.Equal("clear", buttons.Destruction);
        Assert.Equal(["done", "little"], buttons.Buttons);
    }

    [Fact]
    public void Split_DestructiveInMiddle_KeepsOthersInOrder()
    {
        var buttons = ActionSheetChoice.Split(Options, destructiveIndex: 1);

        Assert.Equal("little", buttons.Destruction);
        Assert.Equal(["done", "clear"], buttons.Buttons);
    }

    [Fact]
    public void Split_RejectsInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>(() => ActionSheetChoice.Split(null!, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionSheetChoice.Split(Options, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionSheetChoice.Split(Options, -1));
    }

    // ---- IndexOf ----

    [Fact]
    public void IndexOf_ReturnsIndexOfSelectedOption()
    {
        Assert.Equal(0, ActionSheetChoice.IndexOf(Options, null, "cancel", "done"));
        Assert.Equal(1, ActionSheetChoice.IndexOf(Options, null, "cancel", "little"));
        Assert.Equal(2, ActionSheetChoice.IndexOf(Options, 2, "cancel", "clear"));
    }

    [Fact]
    public void IndexOf_CancelOrClosed_ReturnsNull()
    {
        // iOS はシートの外をタップするとキャンセルの文言、Android は戻るボタンで null が返る
        Assert.Null(ActionSheetChoice.IndexOf(Options, 2, "cancel", "cancel"));
        Assert.Null(ActionSheetChoice.IndexOf(Options, 2, "cancel", null));
    }

    [Fact]
    public void IndexOf_UnknownText_ReturnsNull()
    {
        Assert.Null(ActionSheetChoice.IndexOf(Options, null, "cancel", "something else"));
        Assert.Null(ActionSheetChoice.IndexOf(Options, null, "cancel", ""));
    }

    [Fact]
    public void IndexOf_IsCaseSensitive()
    {
        Assert.Null(ActionSheetChoice.IndexOf(Options, null, "cancel", "DONE"));
    }

    [Fact]
    public void IndexOf_OptionSameAsCancel_TreatedAsCancel()
    {
        // 区別できないときは、何もしない側（キャンセル）に倒す
        string[] options = ["cancel", "done"];
        Assert.Null(ActionSheetChoice.IndexOf(options, null, "cancel", "cancel"));
    }

    [Fact]
    public void IndexOf_DuplicateTexts_PrefersDestructiveThenFirst()
    {
        string[] options = ["same", "same", "same"];
        Assert.Equal(2, ActionSheetChoice.IndexOf(options, 2, "cancel", "same"));
        Assert.Equal(0, ActionSheetChoice.IndexOf(options, null, "cancel", "same"));
    }

    [Fact]
    public void IndexOf_RejectsInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>(() => ActionSheetChoice.IndexOf(null!, null, "cancel", "done"));
        Assert.Throws<ArgumentNullException>(() => ActionSheetChoice.IndexOf(Options, null, null!, "done"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionSheetChoice.IndexOf(Options, 5, "cancel", "done"));
    }

    // ---- 往復 ----

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SplitThenIndexOf_RoundTripsEveryOption(int? destructiveIndex)
    {
        var buttons = ActionSheetChoice.Split(Options, destructiveIndex);
        var shown = buttons.Destruction is null ? buttons.Buttons : [buttons.Destruction, .. buttons.Buttons];

        var indexes = shown.Select(text => ActionSheetChoice.IndexOf(Options, destructiveIndex, "cancel", text)).Order();

        Assert.Equal([0, 1, 2], indexes.Select(i => i!.Value));
    }
}
