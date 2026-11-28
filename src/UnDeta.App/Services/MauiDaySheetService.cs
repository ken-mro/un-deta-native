using UnDeta.Core.Services;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Services;

/// <summary>
/// 日付を指定した記録シートを、背景を透かしたモーダル（<see cref="DayRecordSheetPage"/>）として下から出す。閉じるまで待つ。
/// </summary>
public sealed class MauiDaySheetService : IDaySheetService
{
    private readonly IMotionPreferences _motion;

    public MauiDaySheetService(IMotionPreferences motion)
    {
        ArgumentNullException.ThrowIfNull(motion);
        _motion = motion;
    }

    public async Task ShowAsync(DayRecordSheetViewModel sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var navigation = Shell.Current?.Navigation ?? Application.Current?.Windows.FirstOrDefault()?.Page?.Navigation;
        if (navigation is null)
        {
            sheet.Cancel();
            return;
        }

        var page = new DayRecordSheetPage(sheet, _motion);
        try
        {
            // 出し入れの動きはページが自分で行う（背景を暗くしながらカードを下から出す）
            await MainThread.InvokeOnMainThreadAsync(() => navigation.PushModalAsync(page, animated: false));
        }
        catch
        {
            sheet.Cancel();
            throw;
        }

        await page.Closed;
    }
}
