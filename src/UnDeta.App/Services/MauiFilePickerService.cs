using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>
/// OS のファイル選択（<c>FilePicker</c>）。ZIP だけを選ばせる。
/// 選ばれたファイルは信頼できない入力として扱い、中身の検証は Core の BackupReader が行う。
/// </summary>
public sealed class MauiFilePickerService : IFilePickerService
{
    private static readonly FilePickerFileType ZipFileType = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.iOS] = ["public.zip-archive", "com.pkware.zip-archive"],
        [DevicePlatform.Android] = ["application/zip", "application/x-zip-compressed"],
    });

    public async Task<PickedFile?> PickBackupFileAsync(string title)
    {
        var result = await MainThread.InvokeOnMainThreadAsync(() => FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = title,
            FileTypes = ZipFileType,
        }));
        if (result is null)
        {
            return null;
        }

        // FileName は表示用。パスとしては使わない
        var name = string.IsNullOrEmpty(result.FileName) ? "backup.zip" : result.FileName;
        return new PickedFile(name, result.OpenReadAsync);
    }
}
