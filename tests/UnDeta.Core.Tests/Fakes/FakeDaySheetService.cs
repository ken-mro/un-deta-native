using UnDeta.Core.Services;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.Fakes;

/// <summary>
/// テスト用の記録シート。出たシートを記録し、事前に積んだ操作（シートに対して何をして、いつ閉じるか）を順に行う。
/// 何も積んでいなければ、閉じた（キャンセル）扱いにしてすぐ返す。
/// </summary>
public sealed class FakeDaySheetService : IDaySheetService
{
    private readonly Queue<Func<DayRecordSheetViewModel, Task>> _behaviors = new();

    public List<DayRecordSheetViewModel> Shown { get; } = new();

    /// <summary>まだ使われていない操作があるか。</summary>
    public bool HasPendingBehaviors => _behaviors.Count > 0;

    /// <summary>シートが出たときの操作を積む。返す Task が終わるとシートが閉じた扱い。</summary>
    public void Enqueue(Func<DayRecordSheetViewModel, Task> behavior) => _behaviors.Enqueue(behavior);

    /// <summary>選択（null はキャンセル）をしてすぐ閉じる操作を積む。</summary>
    public void EnqueueChoice(DaySheetChoice? choice) => Enqueue(sheet =>
    {
        Choose(sheet, choice);
        return Task.CompletedTask;
    });

    /// <summary>シートのボタンを押す（null はキャンセル）。</summary>
    public static void Choose(DayRecordSheetViewModel sheet, DaySheetChoice? choice)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        switch (choice)
        {
            case DaySheetChoice.Done:
                sheet.ChooseDoneCommand.Execute(null);
                break;
            case DaySheetChoice.Little:
                sheet.ChooseLittleCommand.Execute(null);
                break;
            case DaySheetChoice.Clear:
                sheet.ClearCommand.Execute(null);
                break;
            default:
                sheet.CancelCommand.Execute(null);
                break;
        }
    }

    public Task ShowAsync(DayRecordSheetViewModel sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        Shown.Add(sheet);
        if (_behaviors.TryDequeue(out var behavior))
        {
            return behavior(sheet);
        }

        // 外側をタップして閉じたのと同じ
        sheet.Cancel();
        return Task.CompletedTask;
    }
}
