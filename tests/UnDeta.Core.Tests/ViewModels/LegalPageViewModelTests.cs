using System.ComponentModel;
using System.Text;
using UnDeta.Core.Formatting;
using UnDeta.Core.Legal;
using UnDeta.Core.Services;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 規約・ポリシーの表示（SPEC: 同梱 HTML をアプリ内でオフライン表示、言語に合わせて切り替え。
/// CLAUDE.md: WebView は同梱 HTML だけ、外部 URL は止めてユーザーがタップしたときだけ OS のブラウザで開く）。
/// </summary>
public sealed class LegalPageViewModelTests
{
    private readonly FakeLauncherService _launcher = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly List<string> _opened = new();

    private LegalPageViewModel Create() => new(_launcher, _dialogs, AboutViewModelTests.Texts);

    private Func<string, Task<Stream>> Assets(string html) => path =>
    {
        _opened.Add(path);
        return Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(html)));
    };

    [Fact]
    public void 引数のnullを拒否()
    {
        Assert.Throws<ArgumentNullException>(() => new LegalPageViewModel(null!, _dialogs, AboutViewModelTests.Texts));
        Assert.Throws<ArgumentNullException>(() => new LegalPageViewModel(_launcher, null!, AboutViewModelTests.Texts));
        Assert.Throws<ArgumentNullException>(() => new LegalPageViewModel(_launcher, _dialogs, null!));
    }

    [Fact]
    public void 読み込み前は空()
    {
        var vm = Create();
        Assert.Null(vm.Html);
        Assert.Equal("", vm.Title);
        Assert.False(vm.HasLoadError);
    }

    [Theory]
    [InlineData(LegalDocument.Terms, DisplayLanguage.Japanese, "legal/terms.ja.html", "terms")]
    [InlineData(LegalDocument.Privacy, DisplayLanguage.English, "legal/privacy.en.html", "privacy")]
    public async Task 言語に合わせた同梱HTMLを読む(LegalDocument doc, DisplayLanguage lang, string path, string title)
    {
        var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await vm.LoadAsync(doc, lang, Assets("<p>本文</p>"));

        Assert.Equal([path], _opened);
        Assert.Equal("<p>本文</p>", vm.Html);
        Assert.Equal(title, vm.Title);
        Assert.Equal(doc, vm.Document);
        Assert.False(vm.HasLoadError);
        Assert.Contains(nameof(LegalPageViewModel.Html), changed);
        Assert.Contains(nameof(LegalPageViewModel.Title), changed);
    }

    [Fact]
    public async Task 開けなければ読み込みエラー()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, _ => throw new FileNotFoundException());

        Assert.True(vm.HasLoadError);
        Assert.Null(vm.Html);
        Assert.Equal("terms", vm.Title);
    }

    [Fact]
    public async Task 非同期で失敗しても読み込みエラー()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, _ => Task.FromException<Stream>(new IOException()));

        Assert.True(vm.HasLoadError);
        Assert.Null(vm.Html);
    }

    [Fact]
    public async Task 大きすぎる文書は読まない()
    {
        var vm = Create();
        var big = new string('a', LegalPageViewModel.MaxDocumentBytes + 1);
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, Assets(big));

        Assert.True(vm.HasLoadError);
        Assert.Null(vm.Html);
    }

    [Fact]
    public async Task 上限ちょうどは読める()
    {
        var vm = Create();
        var html = new string('a', LegalPageViewModel.MaxDocumentBytes);
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, Assets(html));

        Assert.False(vm.HasLoadError);
        Assert.Equal(html, vm.Html);
    }

    [Fact]
    public async Task 読み直すとエラーが消える()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, _ => throw new IOException());
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("ok"));

        Assert.False(vm.HasLoadError);
        Assert.Equal("ok", vm.Html);
        Assert.Equal("privacy", vm.Title);
    }

    [Fact]
    public async Task 遷移_読み込み中は同梱HTMLだけを許す()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, Assets("x"));

        Assert.False(vm.OnNavigating("about:blank"));
        Assert.True(vm.OnNavigating("https://example.com/"));
        Assert.Empty(_launcher.OpenedUris);
    }

    [Fact]
    public async Task 遷移_表示後のhttpsはWebViewでは開かずOSのブラウザへ()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("https://www.apple.example/legal/privacy/"));
        await vm.PendingLaunch;

        Assert.Equal([new Uri("https://www.apple.example/legal/privacy/")], _launcher.OpenedUris);
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task 遷移_表示後のmailtoは宛先と決まった件名でメールアプリへ()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.Japanese, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("mailto:" + ExternalLinks.ContactEmail + "?subject=other&body=data"));
        await vm.PendingLaunch;

        Assert.Equal([new EmailRequest(ExternalLinks.ContactEmail, "subject")], _launcher.Emails);
    }

    [Fact]
    public async Task 遷移_ブラウザが開けなければ知らせる()
    {
        _launcher.CanOpenBrowser = false;
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("https://example.com/"));
        await vm.PendingLaunch;

        Assert.Equal([new DialogAlert("open-failed", "no-browser", "ok")], _dialogs.Alerts);
    }

    [Fact]
    public async Task 遷移_メールアプリがなければアドレスを知らせる()
    {
        _launcher.CanComposeEmail = false;
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("mailto:" + ExternalLinks.ContactEmail));
        await vm.PendingLaunch;

        Assert.Equal([new DialogAlert("open-failed", "no-mail:" + ExternalLinks.ContactEmail, "ok")], _dialogs.Alerts);
    }

    [Fact]
    public async Task 遷移_許さないものは止めて何も開かない()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("http://example.com/"));
        Assert.True(vm.OnNavigating("javascript:alert(1)"));
        Assert.True(vm.OnNavigating("file:///android_asset/other.html"));
        Assert.True(vm.OnNavigating(null));
        await vm.PendingLaunch;

        Assert.Empty(_launcher.OpenedUris);
        Assert.Empty(_launcher.Emails);
        Assert.Empty(_dialogs.Alerts);
    }

    [Fact]
    public async Task 遷移_ページ内のリンクは許す()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.False(vm.OnNavigating("about:blank#contact"));
    }

    [Fact]
    public async Task 遷移_開いている途中の連打は1回だけ()
    {
        var gate = new TaskCompletionSource();
        var launcher = new GatedLauncher(gate.Task);
        var vm = new LegalPageViewModel(launcher, _dialogs, AboutViewModelTests.Texts);
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();

        Assert.True(vm.OnNavigating("https://example.com/a"));
        Assert.True(vm.OnNavigating("https://example.com/b"));
        gate.SetResult();
        await vm.PendingLaunch;

        Assert.Equal(1, launcher.Calls);

        Assert.True(vm.OnNavigating("https://example.com/c"));
        await vm.PendingLaunch;
        Assert.Equal(2, launcher.Calls);
    }

    [Fact]
    public async Task 読み直すと読み込み前の扱いに戻る()
    {
        var vm = Create();
        await vm.LoadAsync(LegalDocument.Privacy, DisplayLanguage.English, Assets("x"));
        vm.MarkDocumentLoaded();
        await vm.LoadAsync(LegalDocument.Terms, DisplayLanguage.English, Assets("y"));

        Assert.True(vm.OnNavigating("https://example.com/"));
        await vm.PendingLaunch;
        Assert.Empty(_launcher.OpenedUris);
    }

    private sealed class GatedLauncher(Task gate) : ILauncherService
    {
        public int Calls { get; private set; }

        public Task<bool> ComposeEmailAsync(string to, string subject) => Task.FromResult(true);

        public async Task<bool> OpenBrowserAsync(Uri uri)
        {
            Calls++;
            await gate;
            return true;
        }
    }
}
