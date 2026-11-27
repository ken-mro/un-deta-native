using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

/// <summary>共有の依頼。共有した時点でファイルがあったか・その長さも残す（共有後に一時ファイルを消す流れを確かめるため）。</summary>
public sealed record ShareRequest(string Title, string FilePath, string ContentType, bool FileExisted, long? Length);

/// <summary>テスト用の共有シート。依頼を記録し、<see cref="FailWith"/> を設定すると記録したうえでその例外を投げる。</summary>
public sealed class FakeFileShareService : IFileShareService
{
    public List<ShareRequest> Requests { get; } = new();

    public Exception? FailWith { get; set; }

    public Task ShareFileAsync(string title, string filePath, string contentType)
    {
        var info = new FileInfo(filePath);
        var exists = info.Exists;
        Requests.Add(new ShareRequest(title, filePath, contentType, exists, exists ? info.Length : null));
        return FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);
    }
}
