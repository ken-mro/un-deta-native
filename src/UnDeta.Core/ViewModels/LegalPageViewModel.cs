using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using UnDeta.Core.Formatting;
using UnDeta.Core.Legal;
using UnDeta.Core.Services;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 規約・ポリシーの表示（SPEC: 同梱 HTML をアプリ内でオフライン表示、言語に合わせて切り替え）。
/// HTML はアプリのパッケージから読み、WebView の遷移は <see cref="OnNavigating"/> で判定する
/// （同梱 HTML だけを表示し、外部へのリンクは止めて OS のブラウザ／メールアプリで開く）。
/// </summary>
public sealed partial class LegalPageViewModel : ObservableObject
{
    /// <summary>読み込む文書の上限（同梱の HTML だが、念のため読みながら打ち切る）。</summary>
    public const int MaxDocumentBytes = 512 * 1024;

    private readonly ILauncherService _launcher;
    private readonly IDialogService _dialogs;
    private bool _documentLoaded;

    [ObservableProperty]
    private string? _html;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private bool _hasLoadError;

    public LegalPageViewModel(ILauncherService launcher, IDialogService dialogs, AboutTexts texts)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(texts);

        _launcher = launcher;
        _dialogs = dialogs;
        Texts = texts;
    }

    public AboutTexts Texts { get; }

    /// <summary>表示している文書。</summary>
    public LegalDocument Document { get; private set; }

    /// <summary>外部のアプリを開いている途中の処理（テストで待つため。なければ完了済み）。</summary>
    public Task PendingLaunch { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// 言語に合わせた同梱 HTML を読む。<paramref name="openAsset"/> はパッケージ内の相対パスを受け取って開く
    /// （App では <c>FileSystem.OpenAppPackageFileAsync</c>）。読めない・大きすぎるときは <see cref="HasLoadError"/>。
    /// </summary>
    public async Task LoadAsync(LegalDocument document, DisplayLanguage language, Func<string, Task<Stream>> openAsset)
    {
        ArgumentNullException.ThrowIfNull(openAsset);

        var path = LegalDocuments.AssetPath(document, language);
        Document = document;
        Title = document == LegalDocument.Terms ? Texts.TermsTitle : Texts.PrivacyTitle;
        _documentLoaded = false;

        string? html;
        try
        {
            // 続きの処理（プロパティの更新）は呼び出し元のスレッドで行う
            using var stream = await openAsset(path);
            html = await ReadLimitedAsync(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or DecoderFallbackException)
        {
            html = null;
        }

        Html = html;
        HasLoadError = html is null;
    }

    /// <summary>WebView が同梱 HTML の表示を終えた（これ以降の遷移はユーザーのタップによるもの）。</summary>
    public void MarkDocumentLoaded() => _documentLoaded = true;

    /// <summary>
    /// WebView の遷移の判定。止めるなら true（WebView の Navigating の Cancel に当てる）。
    /// https・mailto は止めたうえで OS のブラウザ／メールアプリを開く（開いている途中の連打は無視）。
    /// </summary>
    public bool OnNavigating(string? url)
    {
        var decision = LegalLinkPolicy.Decide(url, _documentLoaded);
        switch (decision.Action)
        {
            case LegalLinkAction.Allow:
                return false;
            case LegalLinkAction.OpenBrowser:
            case LegalLinkAction.ComposeEmail:
                if (PendingLaunch.IsCompleted)
                {
                    PendingLaunch = LaunchAsync(decision);
                }
                return true;
            default:
                return true;
        }
    }

    private async Task LaunchAsync(LegalLinkDecision decision)
    {
        if (decision is { Action: LegalLinkAction.OpenBrowser, WebUri: { } uri })
        {
            if (!await _launcher.OpenBrowserAsync(uri))
            {
                await _dialogs.AlertAsync(Texts.OpenFailedTitle, Texts.BrowserUnavailable, Texts.Ok);
            }
        }
        else if (decision is { Action: LegalLinkAction.ComposeEmail, EmailAddress: { } address })
        {
            if (!await _launcher.ComposeEmailAsync(address, Texts.ContactSubject))
            {
                await _dialogs.AlertAsync(Texts.OpenFailedTitle, Texts.EmailUnavailable(address), Texts.Ok);
            }
        }
    }

    // UTF-8 として読み、上限を超えたら null（全部を読み込む前に打ち切る）
    private static async Task<string?> ReadLimitedAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxDocumentBytes)
            {
                return null;
            }
            buffer.Write(chunk, 0, read);
        }

        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        if (bytes.StartsWith(Encoding.UTF8.Preamble))
        {
            bytes = bytes[Encoding.UTF8.Preamble.Length..];
        }
        return encoding.GetString(bytes);
    }
}
