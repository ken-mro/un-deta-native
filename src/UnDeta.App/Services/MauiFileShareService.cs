using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>OS の共有シート（<c>Share.RequestAsync</c> + <c>ShareFileRequest</c>）。</summary>
public sealed class MauiFileShareService : IFileShareService
{
    public Task ShareFileAsync(string title, string filePath, string contentType) =>
        MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = title,
            File = new ShareFile(filePath, contentType),
        }));
}
