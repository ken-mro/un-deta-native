using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// バックアップ催促（SPEC「バックアップ」の催促）。reference/pwa/src/lib/backup-reminder.js の shouldRemindBackup と同じ判定:
/// 記録が1件以上あり、起点（最後のバックアップ日、未実施なら最初の記録日）と「あとで」の日のうち新しい方から 30日以上たっていれば出す。
/// </summary>
public sealed class BackupReminderTests : IDisposable
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.CreateCustomTimeZone("test-jst", TimeSpan.FromHours(9), "JST", "JST");

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private static Dictionary<string, RecordStatus> R(params (string Date, RecordStatus Status)[] items) =>
        items.ToDictionary(i => i.Date, i => i.Status, StringComparer.Ordinal);

    // ---- 純粋関数（PWA と同じ引数） ----

    [Fact]
    public void RemindAfterDays_Is30()
    {
        Assert.Equal(30, BackupReminder.RemindAfterDays);
    }

    [Fact]
    public void NoRecords_NeverReminds()
    {
        Assert.False(BackupReminder.ShouldRemind(R(), null, null, "2026-11-27"));
        Assert.False(BackupReminder.ShouldRemind(R(), "2020-01-01", null, "2026-11-27"));
    }

    [Fact]
    public void OnlyUnrecordedValues_CountAsNoRecords()
    {
        // ネイティブ版では未記録（0）を辞書に入れないが、入っていても記録として数えない
        var records = R(("2026-01-01", RecordStatus.None));
        Assert.False(BackupReminder.ShouldRemind(records, null, null, "2026-11-27"));
    }

    [Theory]
    [InlineData("2026-11-26", false)] // 29日
    [InlineData("2026-11-27", true)]  // 30日ちょうど
    [InlineData("2026-12-31", true)]
    public void FromLastBackup_RemindsAt30Days(string today, bool expected)
    {
        var records = R(("2026-10-01", Done));
        Assert.Equal(expected, BackupReminder.ShouldRemind(records, "2026-10-28", null, today));
    }

    [Theory]
    [InlineData("2026-10-30", false)]
    [InlineData("2026-10-31", true)]
    public void NeverBackedUp_CountsFromFirstRecord(string today, bool expected)
    {
        var records = R(("2026-10-20", Little), ("2026-10-01", Done), ("2026-10-10", Done));
        Assert.Equal(expected, BackupReminder.ShouldRemind(records, null, null, today));
    }

    [Fact]
    public void FirstRecordIsEarliestByDate_NotInsertionOrder()
    {
        var records = R(("2026-10-25", Done), ("2026-10-01", Done));
        Assert.True(BackupReminder.ShouldRemind(records, null, null, "2026-10-31"));
    }

    [Theory]
    [InlineData("2026-12-01", false)] // あとで（11/05）から 26日
    [InlineData("2026-12-05", true)]  // 30日
    public void Dismissed_LaterThanBackup_PostponesFromDismissedDay(string today, bool expected)
    {
        var records = R(("2026-09-01", Done));
        Assert.Equal(expected, BackupReminder.ShouldRemind(records, "2026-10-01", "2026-11-05", today));
    }

    [Fact]
    public void Dismissed_EarlierThanBackup_UsesBackup()
    {
        var records = R(("2026-09-01", Done));
        Assert.False(BackupReminder.ShouldRemind(records, "2026-11-01", "2026-09-15", "2026-11-30"));
        Assert.True(BackupReminder.ShouldRemind(records, "2026-11-01", "2026-09-15", "2026-12-01"));
    }

    [Fact]
    public void Dismissed_WithoutBackup_UsesNewerOfFirstRecordAndDismissed()
    {
        var records = R(("2026-09-01", Done));
        Assert.False(BackupReminder.ShouldRemind(records, null, "2026-11-01", "2026-11-30"));
        Assert.True(BackupReminder.ShouldRemind(records, null, "2026-11-01", "2026-12-01"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-02-30")]
    [InlineData("2026/10/01")]
    [InlineData("not-a-date")]
    public void InvalidLastBackupKey_IsTreatedAsNeverBackedUp(string invalid)
    {
        var records = R(("2026-10-01", Done));
        Assert.True(BackupReminder.ShouldRemind(records, invalid, null, "2026-10-31"));
        Assert.False(BackupReminder.ShouldRemind(records, invalid, null, "2026-10-30"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-13-01")]
    [InlineData("x")]
    public void InvalidDismissedKey_IsIgnored(string invalid)
    {
        var records = R(("2026-09-01", Done));
        Assert.True(BackupReminder.ShouldRemind(records, "2026-10-01", invalid, "2026-10-31"));
    }

    [Fact]
    public void BaselineInFuture_DoesNotRemind()
    {
        // 端末の時計を戻した場合など。負の日数は 30 未満なので出さない
        var records = R(("2026-09-01", Done));
        Assert.False(BackupReminder.ShouldRemind(records, "2027-01-01", null, "2026-11-27"));
    }

    [Fact]
    public void InvalidTodayKey_Throws_WithoutValue()
    {
        var ex = Assert.Throws<FormatException>(() => BackupReminder.ShouldRemind(R(("2026-01-01", Done)), null, null, "2026-99-99"));
        Assert.DoesNotContain("2026", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidRecordKey_Throws_WithoutValue()
    {
        var ex = Assert.Throws<FormatException>(() => BackupReminder.ShouldRemind(R(("2026-02-30", Done)), null, null, "2026-11-27"));
        Assert.DoesNotContain("2026", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NullRecords_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => BackupReminder.ShouldRemind(null!, null, null, "2026-11-27"));
    }

    [Fact]
    public void DateOnlyOverload_MatchesStringOverload()
    {
        var records = R(("2026-10-01", Done));
        Assert.True(BackupReminder.ShouldRemind(records, new DateOnly(2026, 10, 28), null, new DateOnly(2026, 11, 27)));
        Assert.False(BackupReminder.ShouldRemind(records, new DateOnly(2026, 10, 28), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 27)));
        Assert.True(BackupReminder.ShouldRemind(records, null, null, new DateOnly(2026, 10, 31)));
    }

    // ---- last_backup_at（ISO 8601 UTC）からローカル日付へ ----

    [Theory]
    [InlineData("2026-11-26T14:59:59.999Z", "2026-11-26")]
    [InlineData("2026-11-26T15:00:00.000Z", "2026-11-27")] // JST では翌日
    [InlineData("2026-01-01T00:00:00.000Z", "2026-01-01")]
    public void LocalDateOf_ConvertsUtcToZoneDate(string iso, string expected)
    {
        Assert.Equal(DateKey.Parse(expected), BackupReminder.LocalDateOf(iso, Tokyo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-11-26")]
    [InlineData("2026-11-26T15:00:00")]           // オフセットなし
    [InlineData("2026-11-26T15:00:00.000+09:00")] // 書き出しが書く形式（Z）以外
    [InlineData("2026-02-30T00:00:00.000Z")]
    [InlineData("garbage")]
    public void LocalDateOf_InvalidValue_ReturnsNull(string? iso)
    {
        Assert.Null(BackupReminder.LocalDateOf(iso, Tokyo));
    }

    [Fact]
    public void LocalDateOf_IsCultureInvariant()
    {
        var original = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("th-TH");
            Assert.Equal(new DateOnly(2026, 11, 27), BackupReminder.LocalDateOf("2026-11-26T15:00:00.000Z", Tokyo));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    // ---- リポジトリ（meta）と組み合わせた判定・「あとで」 ----

    private RecordRepository CreateRepo(FixedClock clock, params (string Date, RecordStatus Status)[] items)
    {
        var repo = new RecordRepository(_dir.File("undeta.db3"), clock);
        repo.Initialize();
        foreach (var (date, status) in items)
        {
            repo.Set(DateKey.Parse(date), status);
        }
        return repo;
    }

    private static FixedClock JstClock(int y, int m, int d, int hour = 12) =>
        new(new DateTimeOffset(y, m, d, hour, 0, 0, TimeSpan.FromHours(9)));

    [Fact]
    public void Repository_Empty_DoesNotRemind()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock);
        Assert.False(new BackupReminder(repo, clock, Tokyo).ShouldRemind());
    }

    [Fact]
    public void Repository_NeverBackedUp_CountsFromFirstRecord()
    {
        var clock = JstClock(2026, 10, 30);
        var repo = CreateRepo(clock, ("2026-10-01", Done), ("2026-10-15", Little));
        var reminder = new BackupReminder(repo, clock, Tokyo);

        Assert.False(reminder.ShouldRemind());
        clock.Set(JstClock(2026, 10, 31).Now);
        Assert.True(reminder.ShouldRemind());
    }

    [Fact]
    public void Repository_UsesLastBackupAt_InLocalZone()
    {
        var clock = JstClock(2026, 12, 26);
        var repo = CreateRepo(clock, ("2026-09-01", Done));
        // UTC 11/26 15:00 = JST 11/27 0:00 → 起点は 11/27、12/27 で 30日
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-11-26T15:00:00.000Z");
        var reminder = new BackupReminder(repo, clock, Tokyo);

        Assert.False(reminder.ShouldRemind());
        clock.Set(JstClock(2026, 12, 27, 0).Now);
        Assert.True(reminder.ShouldRemind());
    }

    [Fact]
    public void Repository_AfterExport_DoesNotRemind()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock, ("2026-01-01", Done));
        var reminder = new BackupReminder(repo, clock, Tokyo);
        Assert.True(reminder.ShouldRemind());

        var outDir = _dir.File("out");
        new BackupExporter(repo, clock, "1.0.0").Export(outDir);

        Assert.False(reminder.ShouldRemind());
        clock.Advance(TimeSpan.FromDays(30));
        Assert.True(reminder.ShouldRemind());
    }

    [Fact]
    public void Repository_InvalidLastBackupAt_IsTreatedAsNeverBackedUp()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock, ("2026-11-01", Done));
        repo.SetMeta(MetaKeys.LastBackupAt, "broken");
        var reminder = new BackupReminder(repo, clock, Tokyo);

        Assert.False(reminder.ShouldRemind()); // 最初の記録 11/01 から 26日
        clock.Set(JstClock(2026, 12, 1).Now);
        Assert.True(reminder.ShouldRemind());
    }

    [Fact]
    public void Dismiss_StoresTodayKey_AndPostpones30Days()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock, ("2026-01-01", Done));
        var reminder = new BackupReminder(repo, clock, Tokyo);
        Assert.True(reminder.ShouldRemind());

        reminder.Dismiss();

        Assert.Equal("2026-11-27", repo.GetMeta(MetaKeys.BackupReminderDismissedOn));
        Assert.False(reminder.ShouldRemind());
        clock.Set(JstClock(2026, 12, 26).Now);
        Assert.False(reminder.ShouldRemind());
        clock.Set(JstClock(2026, 12, 27).Now);
        Assert.True(reminder.ShouldRemind());
    }

    [Fact]
    public void Dismiss_DoesNotChangeLastBackupAtOrRecords()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock, ("2026-01-01", Done));
        repo.SetMeta(MetaKeys.LastBackupAt, "2026-01-02T00:00:00.000Z");

        new BackupReminder(repo, clock, Tokyo).Dismiss();

        Assert.Equal("2026-01-02T00:00:00.000Z", repo.GetMeta(MetaKeys.LastBackupAt));
        Assert.Equal(1, repo.Count());
    }

    [Fact]
    public void Repository_InvalidDismissedValue_IsIgnored()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock, ("2026-01-01", Done));
        repo.SetMeta(MetaKeys.BackupReminderDismissedOn, "2099-99-99");
        Assert.True(new BackupReminder(repo, clock, Tokyo).ShouldRemind());
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        var clock = JstClock(2026, 11, 27);
        var repo = CreateRepo(clock);
        Assert.Throws<ArgumentNullException>(() => new BackupReminder(null!, clock));
        Assert.Throws<ArgumentNullException>(() => new BackupReminder(repo, null!));
    }

    [Fact]
    public void MetaKeys_DismissedKeyName()
    {
        Assert.Equal("backup_reminder_dismissed_on", MetaKeys.BackupReminderDismissedOn);
    }
}
