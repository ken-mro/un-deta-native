using System.Globalization;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.Backup;

/// <summary>
/// バックアップ催促の判定。reference/pwa/src/lib/backup-reminder.js の shouldRemindBackup と同じ:
/// 記録が1件以上あり、起点（最後のバックアップ日、未実施なら最初の記録日）と「あとで」の日のうち新しい方から
/// <see cref="RemindAfterDays"/> 日以上たっていれば催促する。不正な最後のバックアップ日は「未実施」、不正な「あとで」の日は無視する。
/// 例外メッセージには日付（記録データ）を含めない。
/// </summary>
public sealed class BackupReminder
{
    /// <summary>催促するまでの日数。</summary>
    public const int RemindAfterDays = 30;

    private readonly RecordRepository _repository;
    private readonly IClock _clock;
    private readonly TimeZoneInfo _zone;

    /// <param name="repository">記録と meta（<see cref="MetaKeys.LastBackupAt"/> / <see cref="MetaKeys.BackupReminderDismissedOn"/>）。</param>
    /// <param name="clock">今日の日付。</param>
    /// <param name="zone"><see cref="MetaKeys.LastBackupAt"/>（UTC）をローカル日付にするタイムゾーン。省略時は端末のタイムゾーン。</param>
    public BackupReminder(RecordRepository repository, IClock clock, TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        _repository = repository;
        _clock = clock;
        _zone = zone ?? TimeZoneInfo.Local;
    }

    /// <summary>今、催促を出すか。</summary>
    public bool ShouldRemind()
    {
        var lastBackup = LocalDateOf(_repository.GetMeta(MetaKeys.LastBackupAt), _zone);
        var dismissed = DateKey.TryParse(_repository.GetMeta(MetaKeys.BackupReminderDismissedOn), out var d) ? d : (DateOnly?)null;
        return ShouldRemind(_repository.GetAll(), lastBackup, dismissed, _clock.Today);
    }

    /// <summary>「あとで」: 今日の日付を記録し、そこから <see cref="RemindAfterDays"/> 日は催促しない。記録や最後のバックアップ日は変えない。</summary>
    public void Dismiss() =>
        _repository.SetMeta(MetaKeys.BackupReminderDismissedOn, DateKey.ToKey(_clock.Today));

    /// <summary>
    /// PWA と同じ引数の判定（日付キー）。<paramref name="lastBackupKey"/> / <paramref name="dismissedKey"/> が不正なら無いものとして扱う。
    /// <paramref name="todayKey"/>、または記録として扱う日のキーが不正なら <see cref="FormatException"/>。
    /// </summary>
    public static bool ShouldRemind(
        IReadOnlyDictionary<string, RecordStatus> records, string? lastBackupKey, string? dismissedKey, string todayKey)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (!DateKey.TryParse(todayKey, out var today))
        {
            throw new FormatException("不正な日付キーです。");
        }
        return ShouldRemind(records, ParseOrNull(lastBackupKey), ParseOrNull(dismissedKey), today);
    }

    /// <inheritdoc cref="ShouldRemind(IReadOnlyDictionary{string, RecordStatus}, string?, string?, string)"/>
    public static bool ShouldRemind(
        IReadOnlyDictionary<string, RecordStatus> records, DateOnly? lastBackup, DateOnly? dismissed, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);

        var first = FirstRecordedDate(records);
        if (first is null)
        {
            return false;
        }

        var baseline = lastBackup ?? first.Value;
        if (dismissed is { } dismissedDate && dismissedDate > baseline)
        {
            baseline = dismissedDate;
        }
        return today.DayNumber - baseline.DayNumber >= RemindAfterDays;
    }

    /// <summary>
    /// <see cref="MetaKeys.LastBackupAt"/> の値（書き出しが書く <c>yyyy-MM-ddTHH:mm:ss.fffZ</c>）を、指定したタイムゾーンのローカル日付にする。
    /// 値がない・形式が違うなら null。
    /// </summary>
    public static DateOnly? LocalDateOf(string? isoUtc, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (string.IsNullOrEmpty(isoUtc)
            || !DateTime.TryParseExact(
                isoUtc,
                "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var utc))
        {
            return null;
        }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
    }

    private static DateOnly? ParseOrNull(string? key) => DateKey.TryParse(key, out var date) ? date : null;

    private static DateOnly? FirstRecordedDate(IReadOnlyDictionary<string, RecordStatus> records)
    {
        DateOnly? first = null;
        foreach (var (key, status) in records)
        {
            if (!RecordStatuses.IsRecorded(status))
            {
                continue;
            }
            if (!DateKey.TryParse(key, out var date))
            {
                throw new FormatException("不正な日付キーが含まれています。");
            }
            if (first is null || date < first)
            {
                first = date;
            }
        }
        return first;
    }
}
