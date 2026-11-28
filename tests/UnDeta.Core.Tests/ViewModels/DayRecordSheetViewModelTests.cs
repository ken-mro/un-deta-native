using UnDeta.Core.Effects;
using UnDeta.Core.Records;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 日付を指定した記録シート（SPEC「機能」4）: 見出しはその日の日付、ホームと同じ「出た」「ちょっと出た」、
/// 記録済みの状態の強調、「記録を消す」（記録があるときだけ）「キャンセル」。キャラクターを押すとホームと同じ演出をしてから閉じる。
/// </summary>
public sealed class DayRecordSheetViewModelTests
{
    private static readonly DateOnly Day = new(2026, 11, 3);

    internal static readonly CalendarEditTexts Texts = new(
        d => "title:" + DateKey.ToKey(d),
        "done",
        "little",
        "clear",
        "cancel",
        "yay",
        "yay-little",
        s => s + " (recorded)");

    private readonly FakeMotionPreferences _motion = new();

    private DayRecordSheetViewModel Create(RecordStatus current = RecordStatus.None) => new(Day, current, Texts, _motion);

    // ---- 作るとき ----

    [Fact]
    public void Constructor_RejectsNullAndUnknownStatus()
    {
        Assert.Throws<ArgumentNullException>(() => new DayRecordSheetViewModel(Day, RecordStatus.None, null!, _motion));
        Assert.Throws<ArgumentNullException>(() => new DayRecordSheetViewModel(Day, RecordStatus.None, Texts, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DayRecordSheetViewModel(Day, (RecordStatus)2, Texts, _motion));
    }

    [Fact]
    public void Texts_ComeFromCalendarEditTexts()
    {
        var sheet = Create();

        Assert.Equal(Day, sheet.Date);
        Assert.Equal("title:2026-11-03", sheet.Title);
        Assert.Equal("done", sheet.DoneText);
        Assert.Equal("little", sheet.LittleText);
        Assert.Equal("clear", sheet.ClearText);
        Assert.Equal("cancel", sheet.CancelText);
    }

    // ---- 記録済みの状態の強調 ----

    [Fact]
    public void NoRecord_NothingEmphasised_AndCannotClear()
    {
        var sheet = Create(RecordStatus.None);

        Assert.False(sheet.IsDoneCurrent);
        Assert.False(sheet.IsLittleCurrent);
        Assert.False(sheet.CanClear);
        Assert.False(sheet.ClearCommand.CanExecute(null));
        Assert.Equal("done", sheet.DoneDescription);
        Assert.Equal("little", sheet.LittleDescription);
    }

    [Fact]
    public void DoneRecord_EmphasisesDone_AndCanClear()
    {
        var sheet = Create(RecordStatus.Done);

        Assert.True(sheet.IsDoneCurrent);
        Assert.False(sheet.IsLittleCurrent);
        Assert.True(sheet.CanClear);
        Assert.True(sheet.ClearCommand.CanExecute(null));
        Assert.Equal("done (recorded)", sheet.DoneDescription);
        Assert.Equal("little", sheet.LittleDescription);
    }

    [Fact]
    public void LittleRecord_EmphasisesLittle_AndCanClear()
    {
        var sheet = Create(RecordStatus.Little);

        Assert.False(sheet.IsDoneCurrent);
        Assert.True(sheet.IsLittleCurrent);
        Assert.True(sheet.CanClear);
        Assert.Equal("done", sheet.DoneDescription);
        Assert.Equal("little (recorded)", sheet.LittleDescription);
    }

    // ---- 選ぶ ----

    [Fact]
    public void Result_IsPendingUntilChosen()
    {
        var sheet = Create();

        Assert.False(sheet.Result.IsCompleted);
        Assert.False(sheet.IsChosen);
        Assert.Equal(TimeSpan.Zero, sheet.CloseDelay);
    }

    [Theory]
    [InlineData(DaySheetChoice.Done, CelebrationKind.Done, "yay")]
    [InlineData(DaySheetChoice.Little, CelebrationKind.Little, "yay-little")]
    public async Task ChoosingCharacter_CompletesResultAndCelebrates(DaySheetChoice choice, CelebrationKind kind, string text)
    {
        var sheet = Create();
        var effects = new List<CelebrationEffect>();
        sheet.CelebrationShown += (_, e) => effects.Add(e);

        FakeDaySheetService.Choose(sheet, choice);

        Assert.True(sheet.Result.IsCompleted);
        Assert.Equal(choice, await sheet.Result);
        var effect = Assert.Single(effects);
        Assert.Equal(kind, effect.Kind);
        Assert.Equal(text, effect.Text);
        Assert.True(effect.IsAnimated);
        Assert.NotEmpty(effect.Sparkles);
        Assert.True(sheet.IsChosen);
        // 演出を見せてから閉じる
        Assert.Equal(effect.Duration, sheet.CloseDelay);
    }

    [Fact]
    public void ChoosingCharacter_WithReduceMotion_CelebratesQuietly()
    {
        _motion.IsReduceMotionEnabled = true;
        var sheet = Create();
        CelebrationEffect? effect = null;
        sheet.CelebrationShown += (_, e) => effect = e;

        sheet.ChooseDoneCommand.Execute(null);

        Assert.NotNull(effect);
        Assert.False(effect.IsAnimated);
        Assert.Empty(effect.Sparkles);
        Assert.Equal("yay", effect.Text);
        Assert.Equal(effect.Duration, sheet.CloseDelay);
    }

    [Fact]
    public void ReduceMotion_IsReadWhenChoosing()
    {
        var sheet = Create();
        _motion.IsReduceMotionEnabled = true; // シートを出した後に設定が変わった
        CelebrationEffect? effect = null;
        sheet.CelebrationShown += (_, e) => effect = e;

        sheet.ChooseLittleCommand.Execute(null);

        Assert.False(effect!.IsAnimated);
    }

    [Fact]
    public void ChoosingTheAlreadyRecordedStatus_StillCelebrates()
    {
        var sheet = Create(RecordStatus.Done);
        var count = 0;
        sheet.CelebrationShown += (_, _) => count++;

        sheet.ChooseDoneCommand.Execute(null);

        Assert.Equal(1, count);
        Assert.Equal(DaySheetChoice.Done, sheet.Result.Result);
    }

    [Fact]
    public async Task Clear_CompletesAtOnceWithoutCelebration()
    {
        var sheet = Create(RecordStatus.Little);
        var count = 0;
        sheet.CelebrationShown += (_, _) => count++;

        sheet.ClearCommand.Execute(null);

        Assert.Equal(DaySheetChoice.Clear, await sheet.Result);
        Assert.Equal(0, count);
        Assert.Equal(TimeSpan.Zero, sheet.CloseDelay);
    }

    [Fact]
    public void Clear_WithoutRecord_IsIgnoredEvenIfExecuted()
    {
        var sheet = Create(RecordStatus.None);

        sheet.ClearCommand.Execute(null);

        Assert.False(sheet.Result.IsCompleted);
        Assert.False(sheet.IsChosen);
    }

    [Fact]
    public async Task Cancel_CompletesWithNull()
    {
        var sheet = Create(RecordStatus.Done);
        var count = 0;
        sheet.CelebrationShown += (_, _) => count++;

        sheet.CancelCommand.Execute(null);

        Assert.Null(await sheet.Result);
        Assert.Equal(0, count);
        Assert.Equal(TimeSpan.Zero, sheet.CloseDelay);
    }

    [Fact]
    public async Task Cancel_FromDismissPath_CompletesWithNull()
    {
        // 外側のタップ・戻るボタン・下へのスワイプ
        var sheet = Create();

        sheet.Cancel();

        Assert.Null(await sheet.Result);
    }

    // ---- 2回目は無視 ----

    [Fact]
    public async Task SecondChoice_IsIgnored()
    {
        var sheet = Create(RecordStatus.Done);
        var count = 0;
        sheet.CelebrationShown += (_, _) => count++;

        sheet.ChooseDoneCommand.Execute(null);
        sheet.ChooseLittleCommand.Execute(null);
        sheet.ChooseDoneCommand.Execute(null);
        sheet.ClearCommand.Execute(null);
        sheet.Cancel();

        Assert.Equal(DaySheetChoice.Done, await sheet.Result);
        Assert.Equal(1, count);
    }

    [Fact]
    public void AfterChoosing_CommandsCannotExecute()
    {
        var sheet = Create(RecordStatus.Done);

        sheet.ChooseLittleCommand.Execute(null);

        Assert.False(sheet.ChooseDoneCommand.CanExecute(null));
        Assert.False(sheet.ChooseLittleCommand.CanExecute(null));
        Assert.False(sheet.ClearCommand.CanExecute(null));
        Assert.False(sheet.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void Choosing_RaisesCanExecuteChanged()
    {
        var sheet = Create();
        var changed = 0;
        sheet.ChooseDoneCommand.CanExecuteChanged += (_, _) => changed++;

        sheet.ChooseLittleCommand.Execute(null);

        Assert.True(changed > 0);
    }

    [Fact]
    public async Task CancelAfterCancel_IsHarmless()
    {
        var sheet = Create();

        sheet.Cancel();
        sheet.Cancel();
        sheet.ChooseDoneCommand.Execute(null);

        Assert.Null(await sheet.Result);
        Assert.Equal(TimeSpan.Zero, sheet.CloseDelay);
    }
}
