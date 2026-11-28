using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Effects;
using UnDeta.Core.Records;
using UnDeta.Core.Services;

namespace UnDeta.Core.ViewModels;

/// <summary>記録シートで選んだこと。キャンセル・閉じた場合は null で表す。</summary>
public enum DaySheetChoice
{
    /// <summary>「出た」</summary>
    Done,

    /// <summary>「ちょっと出た」</summary>
    Little,

    /// <summary>「記録を消す」</summary>
    Clear,
}

/// <summary>
/// 日付を指定した記録シート（SPEC「機能」4）。見出しはその日の日付、ホームと同じ「出た」「ちょっと出た」のキャラクターボタン、
/// その日の記録済みの状態の強調、「記録を消す」（記録があるときだけ）「キャンセル」。
/// キャラクターを選ぶとすぐ <see cref="Result"/> が決まり、ホームと同じ演出（<see cref="CelebrationShown"/>）を出す。
/// 画面は <see cref="CloseDelay"/> だけ演出を見せてから閉じる。「記録を消す」「キャンセル」は演出なしですぐ閉じる。
/// 選べるのは1回だけで、2回目以降の選択は無視する。
/// </summary>
public sealed partial class DayRecordSheetViewModel : ObservableObject
{
    private readonly TaskCompletionSource<DaySheetChoice?> _result = new();
    private readonly CalendarEditTexts _texts;
    private readonly IMotionPreferences _motion;

    public DayRecordSheetViewModel(DateOnly date, RecordStatus current, CalendarEditTexts texts, IMotionPreferences motion)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(motion);
        if (!RecordStatuses.IsDefined(current))
        {
            throw new ArgumentOutOfRangeException(nameof(current), "未定義の状態値です。");
        }

        _texts = texts;
        _motion = motion;
        Date = date;
        Current = current;
        Title = texts.Title(date);
    }

    /// <summary>キャラクターを選んで演出を出すとき（画面はこれを再生する）。</summary>
    public event EventHandler<CelebrationEffect>? CelebrationShown;

    /// <summary>記録する日。</summary>
    public DateOnly Date { get; }

    /// <summary>シートを出した時点のその日の記録。</summary>
    public RecordStatus Current { get; }

    /// <summary>見出し（その日の日付）。</summary>
    public string Title { get; }

    public string DoneText => _texts.Done;

    public string LittleText => _texts.Little;

    public string ClearText => _texts.Clear;

    public string CancelText => _texts.Cancel;

    /// <summary>「出た」で記録済みか（ホームの今日の状態と同じ枠で強調する）。</summary>
    public bool IsDoneCurrent => Current == RecordStatus.Done;

    /// <summary>「ちょっと出た」で記録済みか。</summary>
    public bool IsLittleCurrent => Current == RecordStatus.Little;

    /// <summary>記録があり「記録を消す」を出すか。</summary>
    public bool CanClear => RecordStatuses.IsRecorded(Current);

    /// <summary>「出た」のボタンの読み上げ（記録済みならそれも伝える）。</summary>
    public string DoneDescription => IsDoneCurrent ? _texts.Recorded(_texts.Done) : _texts.Done;

    /// <summary>「ちょっと出た」のボタンの読み上げ。</summary>
    public string LittleDescription => IsLittleCurrent ? _texts.Recorded(_texts.Little) : _texts.Little;

    /// <summary>もう選んだか（キャンセル・閉じたも含む）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseDoneCommand), nameof(ChooseLittleCommand), nameof(ClearCommand), nameof(CancelCommand))]
    public partial bool IsChosen { get; private set; }

    /// <summary>選んでから閉じるまでの時間。キャラクターを選んだら演出の長さ、それ以外は 0。</summary>
    [ObservableProperty]
    public partial TimeSpan CloseDelay { get; private set; }

    /// <summary>選んだら決まる結果。キャンセル・閉じた場合は null。</summary>
    public Task<DaySheetChoice?> Result => _result.Task;

    /// <summary>キャンセル（外側のタップ・戻るボタン・下へのスワイプでもこれを呼ぶ）。もう選んでいれば何もしない。</summary>
    [RelayCommand(CanExecute = nameof(CanChoose))]
    public void Cancel() => Complete(null);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void ChooseDone() => Celebrate(DaySheetChoice.Done, CelebrationKind.Done, _texts.CelebrationDone);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void ChooseLittle() => Celebrate(DaySheetChoice.Little, CelebrationKind.Little, _texts.CelebrationLittle);

    [RelayCommand(CanExecute = nameof(CanClearNow))]
    private void Clear()
    {
        if (CanClear)
        {
            Complete(DaySheetChoice.Clear);
        }
    }

    private bool CanChoose() => !IsChosen;

    private bool CanClearNow() => CanClear && !IsChosen;

    private void Celebrate(DaySheetChoice choice, CelebrationKind kind, string text)
    {
        if (IsChosen)
        {
            return;
        }

        // 設定は実行中に変わりうるので、押したときに読む
        var style = _motion.IsReduceMotionEnabled ? CelebrationStyle.Reduced : CelebrationStyle.Normal;
        var effect = CelebrationEffect.Create(new Celebration(kind, style), text);
        CloseDelay = effect.Duration;
        IsChosen = true;
        CelebrationShown?.Invoke(this, effect);
        _result.TrySetResult(choice);
    }

    private void Complete(DaySheetChoice? choice)
    {
        if (IsChosen)
        {
            return;
        }

        IsChosen = true;
        _result.TrySetResult(choice);
    }
}
