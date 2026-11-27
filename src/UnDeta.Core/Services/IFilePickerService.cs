namespace UnDeta.Core.Services;

/// <summary>
/// OS のファイル選択（SPEC「復元」: <c>FilePicker</c>）。
/// </summary>
public interface IFilePickerService
{
    /// <summary>
    /// バックアップ ZIP を選ばせる。キャンセルされたら null。
    /// 選ばれたファイルは信頼できない入力として扱い、中身は <see cref="PickedFile.OpenReadAsync"/> から読んで検証する。
    /// </summary>
    Task<PickedFile?> PickBackupFileAsync(string title);
}

/// <summary>選ばれたファイル。<see cref="FileName"/> は表示用で、パスとして使わない。</summary>
public sealed class PickedFile
{
    private readonly Func<Task<Stream>> openRead;

    public PickedFile(string fileName, Func<Task<Stream>> openRead)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentNullException.ThrowIfNull(openRead);
        FileName = fileName;
        this.openRead = openRead;
    }

    /// <summary>表示用のファイル名。</summary>
    public string FileName { get; }

    /// <summary>中身を読むストリームを開く。呼び出し側が Dispose する。</summary>
    public Task<Stream> OpenReadAsync() => openRead();
}
