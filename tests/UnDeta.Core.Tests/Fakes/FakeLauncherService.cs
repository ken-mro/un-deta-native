using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

public sealed record EmailRequest(string To, string Subject);

/// <summary>
/// テスト用のメール・ブラウザ起動。本物と同じく <see cref="ExternalLinks"/> の判定に通らないものは開かずに false を返す。
/// </summary>
public sealed class FakeLauncherService : ILauncherService
{
    public List<EmailRequest> Emails { get; } = new();

    public List<Uri> OpenedUris { get; } = new();

    /// <summary>判定に通らず断った回数。</summary>
    public int RefusedCount { get; private set; }

    /// <summary>false にするとメールアプリがない端末を再現する。</summary>
    public bool CanComposeEmail { get; set; } = true;

    /// <summary>false にするとブラウザが開けない端末を再現する。</summary>
    public bool CanOpenBrowser { get; set; } = true;

    public Task<bool> ComposeEmailAsync(string to, string subject)
    {
        if (!ExternalLinks.IsValidEmailAddress(to) || !ExternalLinks.IsValidEmailSubject(subject))
        {
            RefusedCount++;
            return Task.FromResult(false);
        }

        if (!CanComposeEmail)
        {
            return Task.FromResult(false);
        }

        Emails.Add(new EmailRequest(to, subject));
        return Task.FromResult(true);
    }

    public Task<bool> OpenBrowserAsync(Uri uri)
    {
        if (!ExternalLinks.IsAllowedWebUri(uri))
        {
            RefusedCount++;
            return Task.FromResult(false);
        }

        if (!CanOpenBrowser)
        {
            return Task.FromResult(false);
        }

        OpenedUris.Add(uri);
        return Task.FromResult(true);
    }
}
