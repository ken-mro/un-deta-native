using System.Globalization;
using UnDeta.Core.Backup;
using UnDeta.Core.Formatting;
using UnDeta.Core.Records;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Resources.Strings;

/// <summary>
/// ViewModel に渡す文言（画面・ダイアログ・読み上げ）を resx（<see cref="AppResources"/>）から作る。
/// 言語は作るときのカルチャ（省略時は <see cref="CultureInfo.CurrentUICulture"/>）で決め、日本語以外は英語。
/// 日付・月・曜日・日数は <see cref="DisplayFormat"/> が作り、resx の書式（{0} など）に差し込む。
/// </summary>
public static class LocalizedTexts
{
    public static HomeTexts Home(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            AppTitle = r[nameof(AppResources.Home_AppTitle)],
            TodayDate = date => DisplayFormat.LongDate(date, r.Language),
            DoneButton = r[nameof(AppResources.Common_Done)],
            DoneDescription = r[nameof(AppResources.Home_DoneDescription)],
            LittleButton = r[nameof(AppResources.Common_Little)],
            LittleDescription = r[nameof(AppResources.Home_LittleDescription)],
            StatusNone = r[nameof(AppResources.Home_StatusNone)],
            StatusDone = r[nameof(AppResources.Home_StatusDone)],
            StatusLittle = r[nameof(AppResources.Home_StatusLittle)],
            DaysSince = days => r.Format(nameof(AppResources.Home_DaysSince), DisplayFormat.DayCount(days, r.Language)),
            UndoToday = r[nameof(AppResources.Home_UndoToday)],
            StorageError = r[nameof(AppResources.Home_StorageError)],
            CelebrationDone = r[nameof(AppResources.Home_CelebrationDone)],
            CelebrationLittle = r[nameof(AppResources.Home_CelebrationLittle)],
        };
    }

    public static HomeTabsTexts HomeTabs(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            // タブの名前は各欄の見出しと同じ
            Calendar = r[nameof(AppResources.Calendar_SectionTitle)],
            History = r[nameof(AppResources.Heatmap_SectionTitle)],
            TabHint = r[nameof(AppResources.Home_TabHint)],
            TabSelectedHint = r[nameof(AppResources.Home_TabSelectedHint)],
        };
    }

    public static CalendarTexts CalendarView(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        var done = r[nameof(AppResources.Common_Done)];
        var little = r[nameof(AppResources.Common_Little)];
        var notRecorded = r[nameof(AppResources.Common_NotRecorded)];
        return new()
        {
            SectionTitle = r[nameof(AppResources.Calendar_SectionTitle)],
            MonthTitle = (year, month) => DisplayFormat.MonthHeading(year, month, r.Language),
            MonthSummary = (doneDays, littleDays) => r.Format(
                nameof(AppResources.Calendar_MonthSummary),
                DisplayFormat.DayCount(doneDays, r.Language),
                DisplayFormat.DayCount(littleDays, r.Language)),
            PreviousMonth = r[nameof(AppResources.Calendar_PreviousMonth)],
            NextMonth = r[nameof(AppResources.Calendar_NextMonth)],
            WeekdayHeaders = DisplayFormat.WeekdayHeaders(r.Language),
            DayDescription = (date, status, isToday) => r.Format(
                isToday ? nameof(AppResources.Calendar_DayDescriptionToday) : nameof(AppResources.Calendar_DayDescription),
                DisplayFormat.LongDate(date, r.Language),
                status switch
                {
                    RecordStatus.Done => done,
                    RecordStatus.Little => little,
                    _ => notRecorded,
                }),
            StorageError = r[nameof(AppResources.Calendar_StorageError)],
            BulkStart = r[nameof(AppResources.Calendar_BulkStart)],
            BulkFinish = r[nameof(AppResources.Calendar_BulkFinish)],
            BulkInstruction = r[nameof(AppResources.Calendar_BulkInstruction)],
            InfoButton = r[nameof(AppResources.Common_InfoButton)],
            BulkDone = done,
            BulkLittle = little,
            BulkSelected = r[nameof(AppResources.Calendar_BulkSelected)],
            BulkCellHint = (chosen, current) => chosen == current
                ? r[nameof(AppResources.Calendar_BulkHintClear)]
                : r.Format(nameof(AppResources.Calendar_BulkHintRecord), chosen == RecordStatus.Little ? little : done),
        };
    }

    public static CalendarEditTexts Calendar(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new(
            Title: date => DisplayFormat.LongDate(date, r.Language),
            Done: r[nameof(AppResources.Common_Done)],
            Little: r[nameof(AppResources.Common_Little)],
            Clear: r[nameof(AppResources.CalendarEdit_Clear)],
            Cancel: r[nameof(AppResources.Common_Cancel)],
            CelebrationDone: r[nameof(AppResources.Home_CelebrationDone)],
            CelebrationLittle: r[nameof(AppResources.Home_CelebrationLittle)],
            Recorded: text => r.Format(nameof(AppResources.CalendarEdit_Recorded), text));
    }

    public static HeatmapTexts Heatmap(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new((year, done, little) => r.Format(
            nameof(AppResources.Heatmap_Summary),
            DisplayFormat.YearHeading(year, r.Language),
            DisplayFormat.DayCount(done, r.Language),
            DisplayFormat.DayCount(little, r.Language)));
    }

    public static HeatmapSectionTexts HeatmapSection(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            SectionTitle = r[nameof(AppResources.Heatmap_SectionTitle)],
            Hint = r[nameof(AppResources.Heatmap_Hint)],
            InfoButton = r[nameof(AppResources.Common_InfoButton)],
            MonthLabel = month => DisplayFormat.ShortMonth(month, r.Language),
            // 日曜始まりの7行のうち、月・水・金だけ見出しを出す
            WeekdayLabels =
            [
                "",
                r[nameof(AppResources.Heatmap_WeekdayMonday)],
                "",
                r[nameof(AppResources.Heatmap_WeekdayWednesday)],
                "",
                r[nameof(AppResources.Heatmap_WeekdayFriday)],
                "",
            ],
            LegendDone = r[nameof(AppResources.Common_Done)],
            LegendLittle = r[nameof(AppResources.Common_Little)],
            LegendNone = r[nameof(AppResources.Common_NotRecorded)],
            StorageError = r[nameof(AppResources.Heatmap_StorageError)],
            YearTitle = year => DisplayFormat.YearHeading(year, r.Language),
            YearSummary = (doneDays, littleDays) => r.Format(
                nameof(AppResources.Heatmap_YearSummary),
                DisplayFormat.DayCount(doneDays, r.Language),
                DisplayFormat.DayCount(littleDays, r.Language)),
            PreviousYear = r[nameof(AppResources.Heatmap_PreviousYear)],
            NextYear = r[nameof(AppResources.Heatmap_NextYear)],
        };
    }

    public static BackupTexts Backup(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            ShareTitle = r[nameof(AppResources.Backup_ShareTitle)],
            ErrorTitle = r[nameof(AppResources.Backup_ErrorTitle)],
            ExportFailed = r[nameof(AppResources.Backup_ExportFailed)],
            ShareFailed = r[nameof(AppResources.Backup_ShareFailed)],
            Ok = r[nameof(AppResources.Common_Ok)],
            PickTitle = r[nameof(AppResources.Backup_PickTitle)],
            OpenFailed = r[nameof(AppResources.Backup_OpenFailed)],
            ValidationFailed = error => r[error switch
            {
                BackupError.NewerFormatVersion or BackupError.NewerSchemaVersion => nameof(AppResources.Backup_ValidationNewer),
                _ => nameof(AppResources.Backup_ValidationInvalid),
            }],
            RestoreSummary = (count, first, last) =>
            {
                var records = r.Format(
                    DisplayFormat.Plural(count, r.Language) == PluralCategory.One
                        ? nameof(AppResources.Common_RecordCountOne)
                        : nameof(AppResources.Common_RecordCountOther),
                    count.ToString(CultureInfo.InvariantCulture));
                return first is { } f && last is { } l
                    ? r.Format(
                        nameof(AppResources.Backup_RestoreSummaryRange),
                        records,
                        DisplayFormat.Date(f, r.Language),
                        DisplayFormat.Date(l, r.Language))
                    : records;
            },
            Overwrite = r[nameof(AppResources.Backup_Overwrite)],
            Merge = r[nameof(AppResources.Backup_Merge)],
            Cancel = r[nameof(AppResources.Common_Cancel)],
            ConflictSummary = count => r.Format(nameof(AppResources.Backup_ConflictSummary), DisplayFormat.DayCount(count, r.Language)),
            PreferIncoming = r[nameof(AppResources.Backup_PreferIncoming)],
            PreferCurrent = r[nameof(AppResources.Backup_PreferCurrent)],
            SafetyBackupFailed = r[nameof(AppResources.Backup_SafetyBackupFailed)],
            RestoreFailed = r[nameof(AppResources.Backup_RestoreFailed)],
            RestoreCompletedTitle = r[nameof(AppResources.Backup_RestoreCompletedTitle)],
            RestoreCompleted = r[nameof(AppResources.Backup_RestoreCompleted)],
            PwaStringInvalid = error => r[error switch
            {
                PwaBackupStringError.Empty => nameof(AppResources.Backup_PwaEmpty),
                PwaBackupStringError.UnknownVersion => nameof(AppResources.Backup_PwaUnknownVersion),
                PwaBackupStringError.Checksum => nameof(AppResources.Backup_PwaChecksum),
                _ => nameof(AppResources.Backup_PwaInvalid),
            }],
        };
    }

    public static BackupSectionTexts BackupSection(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            SectionTitle = r[nameof(AppResources.BackupSection_SectionTitle)],
            Hint = r[nameof(AppResources.BackupSection_Hint)],
            ExportHeading = r[nameof(AppResources.BackupSection_ExportHeading)],
            ExportHint = r[nameof(AppResources.BackupSection_ExportHint)],
            ExportButton = r[nameof(AppResources.BackupSection_ExportButton)],
            LastBackup = at => r.Format(
                nameof(AppResources.BackupSection_LastBackup),
                DisplayFormat.DateTime(at, TimeZoneInfo.Local, r.Language)),
            NeverBackedUp = r[nameof(AppResources.BackupSection_NeverBackedUp)],
            RestoreHeading = r[nameof(AppResources.BackupSection_RestoreHeading)],
            RestoreHint = r[nameof(AppResources.BackupSection_RestoreHint)],
            RestoreButton = r[nameof(AppResources.BackupSection_RestoreButton)],
            PwaHeading = r[nameof(AppResources.BackupSection_PwaHeading)],
            PwaHint = r[nameof(AppResources.BackupSection_PwaHint)],
            PwaPlaceholder = r[nameof(AppResources.BackupSection_PwaPlaceholder)],
            PwaImportButton = r[nameof(AppResources.BackupSection_PwaImportButton)],
            DeviceChangeHeading = r[nameof(AppResources.BackupSection_DeviceChangeHeading)],
            DeviceChangeSteps =
            [
                r[nameof(AppResources.BackupSection_DeviceChangeStep1)],
                r[nameof(AppResources.BackupSection_DeviceChangeStep2)],
                r[nameof(AppResources.BackupSection_DeviceChangeStep3)],
            ],
            ReminderTitle = r[nameof(AppResources.BackupSection_ReminderTitle)],
            ReminderText = r[nameof(AppResources.BackupSection_ReminderText)],
            ReminderGo = r[nameof(AppResources.BackupSection_ReminderGo)],
            ReminderLater = r[nameof(AppResources.BackupSection_ReminderLater)],
            OpenBackup = r[nameof(AppResources.BackupSection_OpenBackup)],
            Back = r[nameof(AppResources.Common_Back)],
            StorageError = r[nameof(AppResources.BackupSection_StorageError)],
        };
    }

    public static AboutTexts About(CultureInfo? culture = null)
    {
        var r = new Reader(culture);
        return new()
        {
            SectionTitle = r[nameof(AppResources.About_SectionTitle)],
            LocalOnly = r[nameof(AppResources.About_LocalOnly)],
            NotMedical = r[nameof(AppResources.About_NotMedical)],
            Version = (display, build) => r.Format(nameof(AppResources.About_Version), display, build),
            LegalHeading = r[nameof(AppResources.About_LegalHeading)],
            TermsTitle = r[nameof(AppResources.About_TermsTitle)],
            PrivacyTitle = r[nameof(AppResources.About_PrivacyTitle)],
            ContactHeading = r[nameof(AppResources.About_ContactHeading)],
            ContactButton = r[nameof(AppResources.About_ContactButton)],
            ContactSubject = r[nameof(AppResources.About_ContactSubject)],
            OpenFailedTitle = r[nameof(AppResources.About_OpenFailedTitle)],
            EmailUnavailable = address => r.Format(nameof(AppResources.About_EmailUnavailable), address),
            BrowserUnavailable = r[nameof(AppResources.About_BrowserUnavailable)],
            Ok = r[nameof(AppResources.Common_Ok)],
            Back = r[nameof(AppResources.Common_Back)],
            LoadError = r[nameof(AppResources.About_LoadError)],
            OpenAbout = r[nameof(AppResources.About_SectionTitle)],
        };
    }

    /// <summary>決まったカルチャで resx を引く。キーは <c>nameof(AppResources.X)</c> で渡し、コンパイル時に存在を確かめる。</summary>
    private sealed class Reader(CultureInfo? culture)
    {
        private readonly CultureInfo _culture = culture ?? CultureInfo.CurrentUICulture;

        public DisplayLanguage Language => DisplayFormat.LanguageOf(_culture);

        public string this[string key] =>
            AppResources.ResourceManager.GetString(key, _culture)
            ?? throw new InvalidOperationException("resx に文言がありません: " + key);

        public string Format(string key, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, this[key], args);
    }
}
