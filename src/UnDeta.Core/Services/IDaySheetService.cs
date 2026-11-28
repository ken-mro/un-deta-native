using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Services;

/// <summary>
/// 日付を指定した記録シート（SPEC「機能」4: 下から出る。ホームと同じキャラクターボタンと演出）を出す。
/// 中身と判断は <see cref="DayRecordSheetViewModel"/> が持ち、App 側はそれを表示して閉じるだけ。
/// </summary>
public interface IDaySheetService
{
    /// <summary>
    /// シートを出し、閉じるまで待つ。選んだ結果は <see cref="DayRecordSheetViewModel.Result"/> で受け取る。
    /// キャラクターを選んだら <see cref="DayRecordSheetViewModel.CloseDelay"/> だけ演出を見せてから閉じる。
    /// 外側のタップ・戻るボタン・下へのスワイプで閉じたときは <see cref="DayRecordSheetViewModel.Cancel"/> を呼ぶ。
    /// </summary>
    Task ShowAsync(DayRecordSheetViewModel sheet);
}
