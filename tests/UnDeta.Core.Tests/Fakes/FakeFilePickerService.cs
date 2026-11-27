using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

/// <summary>テスト用のファイル選択。積んだファイルを順に返し、空ならキャンセル（null）。</summary>
public sealed class FakeFilePickerService : IFilePickerService
{
    private readonly Queue<PickedFile?> files = new();

    public List<string> Titles { get; } = new();

    public void EnqueueFile(PickedFile? file) => files.Enqueue(file);

    /// <summary>バイト列から選ばれたファイルを作る（元の配列はコピーするので、あとで書き換えても影響しない）。</summary>
    public static PickedFile FromBytes(string fileName, byte[] bytes)
    {
        var copy = bytes.ToArray();
        return new PickedFile(fileName, () => Task.FromResult<Stream>(new MemoryStream(copy, writable: false)));
    }

    public Task<PickedFile?> PickBackupFileAsync(string title)
    {
        Titles.Add(title);
        return Task.FromResult(files.TryDequeue(out var file) ? file : null);
    }
}
