using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Legal;
using UnDeta.Core.Services;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 「このアプリについて」（SPEC 7）: 端末の中だけに保存されること、バージョン、規約・ポリシー（アプリ内で表示）、
/// 問い合わせ（メールアプリを開く）。規約・ポリシーの画面への移動は <see cref="LegalDocumentRequested"/> で画面に任せる。
/// </summary>
public sealed partial class AboutViewModel : ObservableObject
{
    private readonly ILauncherService _launcher;
    private readonly IDialogService _dialogs;

    public AboutViewModel(IAppInfoService appInfo, ILauncherService launcher, IDialogService dialogs, AboutTexts texts)
    {
        ArgumentNullException.ThrowIfNull(appInfo);
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(texts);

        _launcher = launcher;
        _dialogs = dialogs;
        Texts = texts;
        VersionText = texts.Version(appInfo.DisplayVersion, appInfo.BuildNumber);
    }

    /// <summary>規約・ポリシーを開くよう求められた（画面が表示画面へ移動する）。</summary>
    public event EventHandler<LegalDocument>? LegalDocumentRequested;

    public AboutTexts Texts { get; }

    /// <summary>「バージョン 1.0.0 (1)」。</summary>
    public string VersionText { get; }

    /// <summary>問い合わせ先のメールアドレス。</summary>
    public string ContactEmail => ExternalLinks.ContactEmail;

    /// <summary>メールアプリで問い合わせを作る（宛先と件名だけ）。メールアプリがなければ宛先を知らせる。</summary>
    [RelayCommand]
    private async Task ContactAsync()
    {
        if (!await _launcher.ComposeEmailAsync(ContactEmail, Texts.ContactSubject))
        {
            await _dialogs.AlertAsync(Texts.OpenFailedTitle, Texts.EmailUnavailable(ContactEmail), Texts.Ok);
        }
    }

    [RelayCommand]
    private void OpenTerms() => LegalDocumentRequested?.Invoke(this, LegalDocument.Terms);

    [RelayCommand]
    private void OpenPrivacy() => LegalDocumentRequested?.Invoke(this, LegalDocument.Privacy);
}
