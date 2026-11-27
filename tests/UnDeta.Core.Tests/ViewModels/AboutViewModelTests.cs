using UnDeta.Core.Legal;
using UnDeta.Core.Services;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 「このアプリについて」（SPEC 7: 利用規約・プライバシーポリシー（アプリ内でオフライン表示）、問い合わせ先（メールアプリを開く）、
/// バージョン、「データはこの端末の中だけに保存されます」）。
/// </summary>
public sealed class AboutViewModelTests
{
    internal static AboutTexts Texts { get; } = new()
    {
        SectionTitle = "about",
        LocalOnly = "local-only",
        NotMedical = "not-medical",
        Version = (display, build) => $"version:{display}({build})",
        LegalHeading = "legal-heading",
        TermsTitle = "terms",
        PrivacyTitle = "privacy",
        ContactHeading = "contact-heading",
        ContactButton = "contact",
        ContactSubject = "subject",
        OpenFailedTitle = "open-failed",
        EmailUnavailable = address => "no-mail:" + address,
        BrowserUnavailable = "no-browser",
        Ok = "ok",
        Back = "back",
        LoadError = "load-error",
        OpenAbout = "open-about",
    };

    private readonly FakeAppInfoService _appInfo = new() { DisplayVersion = "1.2.3", BuildNumber = "45" };
    private readonly FakeLauncherService _launcher = new();
    private readonly FakeDialogService _dialogs = new();

    private AboutViewModel Create() => new(_appInfo, _launcher, _dialogs, Texts);

    [Fact]
    public void 引数のnullを拒否()
    {
        Assert.Throws<ArgumentNullException>(() => new AboutViewModel(null!, _launcher, _dialogs, Texts));
        Assert.Throws<ArgumentNullException>(() => new AboutViewModel(_appInfo, null!, _dialogs, Texts));
        Assert.Throws<ArgumentNullException>(() => new AboutViewModel(_appInfo, _launcher, null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new AboutViewModel(_appInfo, _launcher, _dialogs, null!));
    }

    [Fact]
    public void バージョンは表示バージョンとビルド番号から作る()
    {
        var vm = Create();
        Assert.Equal("version:1.2.3(45)", vm.VersionText);
        Assert.Same(Texts, vm.Texts);
    }

    [Fact]
    public void 問い合わせ先はSPECのアドレス()
    {
        Assert.Equal("bacon.dev.6396@gmail.com", Create().ContactEmail);
    }

    [Fact]
    public async Task 問い合わせ_メールアプリを宛先と件名だけで開く()
    {
        var vm = Create();
        await vm.ContactCommand.ExecuteAsync(null);

        var email = Assert.Single(_launcher.Emails);
        Assert.Equal(ExternalLinks.ContactEmail, email.To);
        Assert.Equal("subject", email.Subject);
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task 問い合わせ_メールアプリがなければアドレスを知らせる()
    {
        _launcher.CanComposeEmail = false;
        var vm = Create();
        await vm.ContactCommand.ExecuteAsync(null);

        Assert.Empty(_launcher.Emails);
        var alert = Assert.Single(_dialogs.Alerts);
        Assert.Equal(new DialogAlert("open-failed", "no-mail:" + ExternalLinks.ContactEmail, "ok"), alert);
    }

    [Fact]
    public void 規約とポリシー_どちらを開くかを知らせる()
    {
        var vm = Create();
        var requested = new List<LegalDocument>();
        vm.LegalDocumentRequested += (_, doc) => requested.Add(doc);

        vm.OpenTermsCommand.Execute(null);
        vm.OpenPrivacyCommand.Execute(null);

        Assert.Equal([LegalDocument.Terms, LegalDocument.Privacy], requested);
    }

    [Fact]
    public void 規約とポリシー_購読がなくても落ちない()
    {
        var vm = Create();
        vm.OpenTermsCommand.Execute(null);
        vm.OpenPrivacyCommand.Execute(null);
    }

    [Fact]
    public void 文言はnullを拒否()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { SectionTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { Version = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { EmailUnavailable = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { OpenAbout = null! });
    }
}
