using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>
/// ユーザーがタップしたときだけ、OS のメールアプリ／ブラウザを開く（アプリ自身は通信しない）。
/// <see cref="ExternalLinks"/> の判定に通らない宛先・URL は開かずに false を返す。
/// </summary>
public sealed class MauiLauncherService : ILauncherService
{
    public async Task<bool> ComposeEmailAsync(string to, string subject)
    {
        if (!ExternalLinks.IsValidEmailAddress(to) || !ExternalLinks.IsValidEmailSubject(subject))
        {
            return false;
        }

        if (!Email.Default.IsComposeSupported)
        {
            return false;
        }

        try
        {
            await MainThread.InvokeOnMainThreadAsync(() => Email.Default.ComposeAsync(new EmailMessage
            {
                Subject = subject,
                To = [to],
            }));
            return true;
        }
        catch (FeatureNotSupportedException)
        {
            return false;
        }
    }

    public async Task<bool> OpenBrowserAsync(Uri uri)
    {
        if (!ExternalLinks.IsAllowedWebUri(uri))
        {
            return false;
        }

        try
        {
            return await MainThread.InvokeOnMainThreadAsync(() => Browser.Default.OpenAsync(uri, BrowserLaunchMode.External));
        }
        catch (FeatureNotSupportedException)
        {
            return false;
        }
    }
}
