using System.ComponentModel;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// バックアップ画面とホームの催促に出す文字（SPEC「バックアップ」）: 見出し・説明、作成・共有、復元、
/// PWA 版からの引っ越し、機種変更の手順（番号つき）、最後のバックアップ日時、催促「バックアップしておく？」。
/// 文言そのものは App が resx から作って <see cref="BackupSectionTexts"/> で渡す。
/// </summary>
public sealed class BackupLabelsTests : IDisposable
{
    internal static BackupSectionTexts Texts { get; } = new()
    {
        SectionTitle = "backup",
        Hint = "hint",
        ExportHeading = "export-heading",
        ExportHint = "export-hint",
        ExportButton = "export",
        LastBackup = at => "last:" + at.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
        NeverBackedUp = "never",
        RestoreHeading = "restore-heading",
        RestoreHint = "restore-hint",
        RestoreButton = "restore",
        PwaHeading = "pwa-heading",
        PwaHint = "pwa-hint",
        PwaPlaceholder = "pwa-placeholder",
        PwaImportButton = "pwa-import",
        DeviceChangeHeading = "device-heading",
        DeviceChangeSteps = ["step-a", "step-b", "step-c"],
        ReminderTitle = "reminder-title",
        ReminderText = "reminder-text",
        ReminderGo = "reminder-go",
        ReminderLater = "reminder-later",
        OpenBackup = "open-backup",
        Back = "back",
        StorageError = "storage-error",
    };

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 15, 123, TimeSpan.FromHours(9)));
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeFileShareService _share = new();
    private readonly FakeFilePickerService _picker = new();
    private readonly RecordRepository _repo;

    public BackupLabelsTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    private BackupViewModel CreateBackup()
    {
        var exporter = new BackupExporter(_repo, _clock, "1.0.0");
        var restorer = new BackupRestorer(_repo, exporter, _dir.File("appdata"));
        return new BackupViewModel(_repo, _clock, exporter, restorer, _share, _picker, _dialogs, _dir.File("cache"), TestBackupTexts.Default);
    }

    private (BackupViewModel Backup, BackupLabels Labels) Create()
    {
        var backup = CreateBackup();
        var labels = new BackupLabels(backup, Texts);
        backup.Refresh();
        return (backup, labels);
    }

    private static List<string> TrackChanges(INotifyPropertyChanged o)
    {
        var names = new List<string>();
        o.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    // ---- 文言 ----

    [Fact]
    public void Constructor_rejects_null()
    {
        var backup = CreateBackup();
        Assert.Throws<ArgumentNullException>(() => new BackupLabels(null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new BackupLabels(backup, null!));
    }

    [Fact]
    public void Texts_reject_null_values()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { SectionTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { Hint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ExportHeading = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ExportHint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ExportButton = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { LastBackup = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { NeverBackedUp = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { RestoreHeading = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { RestoreHint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { RestoreButton = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PwaHeading = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PwaHint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PwaPlaceholder = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { PwaImportButton = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { DeviceChangeHeading = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { DeviceChangeSteps = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ReminderTitle = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ReminderText = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ReminderGo = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { ReminderLater = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { OpenBackup = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { Back = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { StorageError = null! });
    }

    [Fact]
    public void Device_change_steps_must_not_be_empty_or_contain_blank_entries()
    {
        Assert.Throws<ArgumentException>(() => Texts with { DeviceChangeSteps = [] });
        Assert.Throws<ArgumentException>(() => Texts with { DeviceChangeSteps = ["a", null!] });
        Assert.Throws<ArgumentException>(() => Texts with { DeviceChangeSteps = ["a", " "] });
    }

    [Fact]
    public void Device_change_steps_are_copied_and_read_only()
    {
        var source = new[] { "a", "b" };
        var texts = Texts with { DeviceChangeSteps = source };
        source[0] = "changed";

        Assert.Equal("a", texts.DeviceChangeSteps[0]);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)texts.DeviceChangeSteps)[0] = "x");
    }

    [Fact]
    public void Exposes_backup_and_texts_for_binding()
    {
        var (backup, labels) = Create();

        Assert.Same(backup, labels.Backup);
        Assert.Same(Texts, labels.Texts);
    }

    // ---- 機種変更の手順 ----

    [Fact]
    public void Device_change_steps_are_numbered_from_one_in_order()
    {
        var (_, labels) = Create();

        Assert.Equal(
            [new BackupStep(1, "step-a"), new BackupStep(2, "step-b"), new BackupStep(3, "step-c")],
            labels.DeviceChangeSteps);
        Assert.Throws<NotSupportedException>(() => ((IList<BackupStep>)labels.DeviceChangeSteps)[0] = new BackupStep(9, "x"));
    }

    [Fact]
    public void Step_number_label_and_accessible_text()
    {
        var step = new BackupStep(2, "step-b");

        Assert.Equal("2.", step.NumberLabel);
        Assert.Equal("2. step-b", step.AccessibleText);
    }

    // ---- 最後のバックアップ日時 ----

    [Fact]
    public void Last_backup_text_says_never_when_not_backed_up()
    {
        var (_, labels) = Create();

        Assert.Equal("never", labels.LastBackupText);
    }

    [Fact]
    public void Last_backup_text_formats_the_last_backup_time()
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T15:04:05.678Z");
        var (_, labels) = Create();

        Assert.Equal("last:2026-11-20T15:04:05.6780000+00:00", labels.LastBackupText);
    }

    [Fact]
    public void Last_backup_text_is_built_at_construction_from_the_current_state()
    {
        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T15:04:05.678Z");
        var backup = CreateBackup();
        backup.Refresh();

        var labels = new BackupLabels(backup, Texts);

        Assert.StartsWith("last:2026-11-20", labels.LastBackupText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Last_backup_text_updates_and_notifies_after_an_export()
    {
        var (backup, labels) = Create();
        var changes = TrackChanges(labels);

        await backup.ExportCommand.ExecuteAsync(null);

        // 書き出しの時刻（2026-11-27 09:30:15.123 +09:00）が UTC で保存される
        Assert.Equal("last:2026-11-27T00:30:15.1230000+00:00", labels.LastBackupText);
        Assert.Single(changes, nameof(BackupLabels.LastBackupText));
    }

    [Fact]
    public void Last_backup_text_does_not_notify_when_unchanged()
    {
        var (backup, labels) = Create();
        var changes = TrackChanges(labels);

        backup.Refresh();

        Assert.Empty(changes);
    }

    [Fact]
    public void Dispose_stops_following_the_view_model()
    {
        var (backup, labels) = Create();
        labels.Dispose();
        labels.Dispose();

        _repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-20T15:04:05.678Z");
        backup.Refresh();

        Assert.Equal("never", labels.LastBackupText);
    }

    // ---- 催促 ----

    [Fact]
    public void Reminder_is_shown_through_the_view_model()
    {
        _repo.Set(new DateOnly(2026, 10, 1), RecordStatus.Done);
        var (backup, labels) = Create();

        Assert.True(labels.Backup.ShouldRemind);

        backup.DismissReminderCommand.Execute(null);

        Assert.False(labels.Backup.ShouldRemind);
    }
}
