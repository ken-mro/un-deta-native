namespace UnDeta.Core.Tests.Storage;

/// <summary>テストごとの一時ディレクトリ。Dispose で中身ごと消す。</summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "undeta-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // 後始末の失敗でテスト結果を変えない
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
