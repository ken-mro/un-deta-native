using System.Text;
using UnDeta.Core.Backup;
using UnDeta.Core.Services;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;

namespace UnDeta.Core.Tests.Services;

/// <summary>ViewModel のテストで使う偽物のサービスが、インターフェースの約束どおりに振る舞うことを確かめる。</summary>
public class FakeServicesTests
{
    // ---- ダイアログ ----

    [Fact]
    public async Task Dialog_records_alerts()
    {
        IDialogService dialogs = new FakeDialogService();

        await dialogs.AlertAsync("Title", "Message", "OK");

        var alert = Assert.Single(((FakeDialogService)dialogs).Alerts);
        Assert.Equal(new DialogAlert("Title", "Message", "OK"), alert);
    }

    [Fact]
    public async Task Dialog_answers_confirms_in_queued_order_and_records_them()
    {
        var fake = new FakeDialogService();
        fake.EnqueueConfirm(true);
        fake.EnqueueConfirm(false);
        IDialogService dialogs = fake;

        Assert.True(await dialogs.ConfirmAsync("T1", "M1", "Yes", "No"));
        Assert.False(await dialogs.ConfirmAsync("T2", "M2", "Overwrite", "Cancel"));

        Assert.Equal(
            new[] { new DialogConfirm("T1", "M1", "Yes", "No"), new DialogConfirm("T2", "M2", "Overwrite", "Cancel") },
            fake.Confirms);
    }

    [Fact]
    public async Task Dialog_fails_loudly_on_an_unexpected_confirm()
    {
        IDialogService dialogs = new FakeDialogService();

        await Assert.ThrowsAsync<InvalidOperationException>(() => dialogs.ConfirmAsync("T", "M", "Yes", "No"));
    }

    [Fact]
    public async Task Dialog_answers_choices_by_index_or_null_for_cancel()
    {
        var fake = new FakeDialogService();
        fake.EnqueueChoice(2);
        fake.EnqueueChoice(null);
        IDialogService dialogs = fake;
        var options = new[] { "Done", "A little", "Clear record" };

        Assert.Equal(2, await dialogs.ChooseAsync("Nov 27", "Cancel", options, destructiveIndex: 2));
        Assert.Null(await dialogs.ChooseAsync("Nov 26", "Cancel", options));

        Assert.Equal(2, fake.Choices.Count);
        Assert.Equal("Nov 27", fake.Choices[0].Title);
        Assert.Equal("Cancel", fake.Choices[0].Cancel);
        Assert.Equal(options, fake.Choices[0].Options);
        Assert.Equal(2, fake.Choices[0].DestructiveIndex);
        Assert.Null(fake.Choices[1].DestructiveIndex);
    }

    [Fact]
    public async Task Dialog_choice_copies_the_options()
    {
        var fake = new FakeDialogService();
        fake.EnqueueChoice(0);
        var options = new List<string> { "A", "B" };

        await fake.ChooseAsync("T", "Cancel", options);
        options[0] = "changed";

        Assert.Equal(new[] { "A", "B" }, fake.Choices[0].Options);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task Dialog_rejects_out_of_range_answers_and_destructive_index(int index)
    {
        var fake = new FakeDialogService();
        fake.EnqueueChoice(index);
        var options = new[] { "A", "B" };

        await Assert.ThrowsAsync<InvalidOperationException>(() => fake.ChooseAsync("T", "Cancel", options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => fake.ChooseAsync("T", "Cancel", options, destructiveIndex: index));
    }

    [Fact]
    public async Task Dialog_rejects_empty_options()
    {
        var fake = new FakeDialogService();

        await Assert.ThrowsAsync<ArgumentException>(() => fake.ChooseAsync("T", "Cancel", Array.Empty<string>()));
    }

    [Fact]
    public async Task Dialog_fails_loudly_on_an_unexpected_choice()
    {
        var fake = new FakeDialogService();

        await Assert.ThrowsAsync<InvalidOperationException>(() => fake.ChooseAsync("T", "Cancel", new[] { "A" }));
    }

    [Fact]
    public async Task Dialog_reports_unused_answers()
    {
        var fake = new FakeDialogService();
        Assert.False(fake.HasPendingAnswers);

        fake.EnqueueConfirm(true);
        Assert.True(fake.HasPendingAnswers);
        await fake.ConfirmAsync("T", "M", "Y", "N");
        Assert.False(fake.HasPendingAnswers);

        fake.EnqueueChoice(0);
        Assert.True(fake.HasPendingAnswers);
    }

    // ---- ファイル共有 ----

    [Fact]
    public async Task Share_records_request_and_whether_the_file_existed_at_that_time()
    {
        using var dir = new TempDirectory();
        var path = dir.File("undeta-backup-20261127-120000.zip");
        await File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);
        var fake = new FakeFileShareService();
        IFileShareService share = fake;

        await share.ShareFileAsync("Backup", path, BackupFormat.ContentType);
        File.Delete(path);
        await share.ShareFileAsync("Backup", path, BackupFormat.ContentType);

        Assert.Equal(2, fake.Requests.Count);
        Assert.Equal(new ShareRequest("Backup", path, "application/zip", FileExisted: true, Length: 3), fake.Requests[0]);
        Assert.False(fake.Requests[1].FileExisted);
        Assert.Null(fake.Requests[1].Length);
    }

    [Fact]
    public async Task Share_can_simulate_a_failure()
    {
        var fake = new FakeFileShareService { FailWith = new IOException("share failed") };

        await Assert.ThrowsAsync<IOException>(() => fake.ShareFileAsync("Backup", "x.zip", BackupFormat.ContentType));
        Assert.Single(fake.Requests);
    }

    [Fact]
    public void Backup_content_type_is_zip()
    {
        Assert.Equal("application/zip", BackupFormat.ContentType);
    }

    // ---- ファイル選択 ----

    [Fact]
    public async Task Picker_returns_null_when_cancelled_and_counts_calls()
    {
        var fake = new FakeFilePickerService();
        IFilePickerService picker = fake;

        Assert.Null(await picker.PickBackupFileAsync("Choose a backup"));
        Assert.Equal(new[] { "Choose a backup" }, fake.Titles);
    }

    [Fact]
    public async Task Picker_returns_the_queued_file_whose_stream_can_be_opened_repeatedly()
    {
        var fake = new FakeFilePickerService();
        fake.EnqueueFile(FakeFilePickerService.FromBytes("undeta-backup.zip", Encoding.ASCII.GetBytes("PK")));
        fake.EnqueueFile(null);

        var file = await fake.PickBackupFileAsync("T");
        Assert.NotNull(file);
        Assert.Equal("undeta-backup.zip", file.FileName);
        for (var i = 0; i < 2; i++)
        {
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);
            Assert.Equal("PK", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
        }

        Assert.Null(await fake.PickBackupFileAsync("T"));
        Assert.Null(await fake.PickBackupFileAsync("T")); // キューが空ならキャンセル扱い
    }

    [Fact]
    public async Task Picked_file_from_bytes_is_isolated_from_the_source_array()
    {
        var bytes = new byte[] { 1, 2 };
        var file = FakeFilePickerService.FromBytes("a.zip", bytes);
        bytes[0] = 9;

        await using var stream = await file.OpenReadAsync();
        Assert.Equal(1, stream.ReadByte());
    }

    [Fact]
    public void Picked_file_requires_name_and_opener()
    {
        Assert.Throws<ArgumentException>(() => new PickedFile("", () => Task.FromResult<Stream>(new MemoryStream())));
        Assert.Throws<ArgumentNullException>(() => new PickedFile("a.zip", null!));
    }

    // ---- モーション設定 ----

    [Fact]
    public void Motion_preference_is_off_by_default_and_can_be_changed()
    {
        var fake = new FakeMotionPreferences();
        IMotionPreferences motion = fake;
        Assert.False(motion.IsReduceMotionEnabled);

        fake.IsReduceMotionEnabled = true;

        Assert.True(motion.IsReduceMotionEnabled);
    }

    // ---- メール・ブラウザ ----

    [Fact]
    public async Task Launcher_records_email_and_browser_requests()
    {
        var fake = new FakeLauncherService();
        ILauncherService launcher = fake;
        var uri = new Uri("https://policies.google.com/privacy");

        Assert.True(await launcher.ComposeEmailAsync(ExternalLinks.ContactEmail, "Un-deta 1.0.0"));
        Assert.True(await launcher.OpenBrowserAsync(uri));

        Assert.Equal(new[] { new EmailRequest(ExternalLinks.ContactEmail, "Un-deta 1.0.0") }, fake.Emails);
        Assert.Equal(new[] { uri }, fake.OpenedUris);
    }

    [Fact]
    public async Task Launcher_reports_false_when_no_app_is_available()
    {
        var fake = new FakeLauncherService { CanComposeEmail = false, CanOpenBrowser = false };

        Assert.False(await fake.ComposeEmailAsync(ExternalLinks.ContactEmail, "S"));
        Assert.False(await fake.OpenBrowserAsync(new Uri("https://example.com/")));
        Assert.Empty(fake.Emails);
        Assert.Empty(fake.OpenedUris);
    }

    [Fact]
    public async Task Launcher_refuses_links_that_are_not_allowed_like_the_real_one_must()
    {
        var fake = new FakeLauncherService();

        Assert.False(await fake.OpenBrowserAsync(new Uri("http://example.com/")));
        Assert.False(await fake.OpenBrowserAsync(new Uri("file:///etc/hosts")));
        Assert.False(await fake.ComposeEmailAsync("a@example.com\r\nBcc: b@example.com", "S"));
        Assert.False(await fake.ComposeEmailAsync(ExternalLinks.ContactEmail, "line1\nline2")); // 件名に改行
        Assert.Empty(fake.Emails);
        Assert.Empty(fake.OpenedUris);
        Assert.Equal(4, fake.RefusedCount);
    }

    [Theory]
    [InlineData("Un-deta 1.0.0 (1)", true)]
    [InlineData("うん、出た。 1.0.0", true)]
    [InlineData("", true)]
    [InlineData("a\rb", false)]
    [InlineData("a\nb", false)]
    [InlineData("a\u0000b", false)]
    [InlineData("a\u2028b", false)]
    public void Email_subject_must_be_a_single_line(string subject, bool expected)
    {
        Assert.Equal(expected, ExternalLinks.IsValidEmailSubject(subject));
    }

    [Fact]
    public void Too_long_email_subject_is_invalid()
    {
        Assert.True(ExternalLinks.IsValidEmailSubject(new string('a', 200)));
        Assert.False(ExternalLinks.IsValidEmailSubject(new string('a', 201)));
        Assert.False(ExternalLinks.IsValidEmailSubject(null));
    }

    // ---- アプリ情報 ----

    [Fact]
    public void App_info_has_defaults_and_can_be_set()
    {
        var fake = new FakeAppInfoService();
        IAppInfoService info = fake;
        Assert.Equal("1.0.0", info.DisplayVersion);
        Assert.Equal("1", info.BuildNumber);

        fake.DisplayVersion = "2.3.4";
        fake.BuildNumber = "56";

        Assert.Equal("2.3.4", info.DisplayVersion);
        Assert.Equal("56", info.BuildNumber);
    }
}
