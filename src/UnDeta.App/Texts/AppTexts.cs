using System.Globalization;
using UnDeta.Core.Backup;
using UnDeta.Core.Formatting;
using UnDeta.Core.Records;
using UnDeta.Core.ViewModels;

namespace UnDeta.App.Texts;

/// <summary>
/// ViewModel に渡す文言（ダイアログ・読み上げ）。
/// 仮の英語の文言。resx のタスク（PLAN「多言語」）で AppResources から引くように置き換える。
/// </summary>
public static class AppTexts
{
    private static DisplayLanguage Language => DisplayFormat.LanguageOf(CultureInfo.CurrentUICulture);

    public static HomeTexts Home() => new()
    {
        AppTitle = "Un-deta",
        LocalOnly = "Your data is stored only on this device. Nothing is sent anywhere.",
        TodayDate = date => DisplayFormat.LongDate(date, Language),
        DoneButton = "Done",
        DoneDescription = "Record Done for today",
        LittleButton = "A little",
        LittleDescription = "Record A little for today",
        StatusNone = "Not recorded yet today",
        StatusDone = "Today: Done",
        StatusLittle = "Today: A little",
        DaysSince = days => $"{DisplayFormat.DayCount(days, Language)} since the last time",
        UndoToday = "Undo today's record",
        StorageError = "Could not save the record.",
        CelebrationDone = "Nice!",
        CelebrationLittle = "Nice, a little!",
    };

    public static CalendarTexts CalendarView() => new()
    {
        SectionTitle = "Calendar",
        MonthTitle = (year, month) => DisplayFormat.MonthHeading(year, month, Language),
        MonthSummary = (done, little) =>
            $"Done {DisplayFormat.DayCount(done, Language)} (a little: {DisplayFormat.DayCount(little, Language)})",
        PreviousMonth = "Previous month",
        NextMonth = "Next month",
        WeekdayHeaders = DisplayFormat.WeekdayHeaders(Language),
        DayDescription = (date, status, isToday) =>
        {
            var state = status switch
            {
                RecordStatus.Done => "Done",
                RecordStatus.Little => "A little",
                _ => "Not recorded",
            };
            var text = $"{DisplayFormat.LongDate(date, Language)}, {state}";
            return isToday ? text + ", today" : text;
        },
        StorageError = "Could not load or save the records.",
    };

    public static CalendarEditTexts Calendar() => new(
        Title: date => DisplayFormat.LongDate(date, Language),
        Done: "Done",
        Little: "A little",
        Clear: "Clear record",
        Cancel: "Cancel");

    public static HeatmapTexts Heatmap() => new((done, little) =>
        $"Days with Done in the past year: {DisplayFormat.DayCount(done, Language)} (a little: {DisplayFormat.DayCount(little, Language)})");

    public static HeatmapSectionTexts HeatmapSection() => new()
    {
        SectionTitle = "History",
        Hint = "Days with Done and A little are shown in color (view only). To fix or undo a record, use the calendar above.",
        MonthLabel = month => Language == DisplayLanguage.Japanese
            ? month.ToString(CultureInfo.InvariantCulture) + "\u6708"
            : CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month),
        WeekdayLabels = Language == DisplayLanguage.Japanese
            ? ["", "\u6708", "", "\u6c34", "", "\u91d1", ""]
            : ["", "Mon", "", "Wed", "", "Fri", ""],
        LegendDone = "Done",
        LegendLittle = "A little",
        LegendNone = "Not recorded",
        StorageError = "Could not load the records.",
    };

    public static BackupTexts Backup() => new()
    {
        ShareTitle = "Save backup",
        ErrorTitle = "Something went wrong",
        ExportFailed = "Could not create the backup.",
        ShareFailed = "The backup was not handed over, so it was not saved.",
        Ok = "OK",
        PickTitle = "Choose a backup file",
        OpenFailed = "Could not open the file. Nothing was changed.",
        ValidationFailed = error => error switch
        {
            BackupError.NewerFormatVersion or BackupError.NewerSchemaVersion =>
                "This backup was made by a newer version. Please update the app. Nothing was changed.",
            _ => "This file cannot be used as a backup. Nothing was changed.",
        },
        RestoreSummary = (count, first, last) => first is { } f && last is { } l
            ? $"{count} records ({DisplayFormat.Date(f, Language)} - {DisplayFormat.Date(l, Language)})"
            : $"{count} records",
        Overwrite = "Replace",
        Merge = "Merge",
        Cancel = "Cancel",
        ConflictSummary = count => $"{DisplayFormat.DayCount(count, Language)} have different records. Which should be kept?",
        PreferIncoming = "Use the backup",
        PreferCurrent = "Keep current",
        SafetyBackupFailed = "Could not save the current records first, so nothing was restored.",
        RestoreFailed = "Could not restore. Your records were not changed.",
        RestoreCompletedTitle = "Restored",
        RestoreCompleted = "Your records were restored.",
        PwaStringInvalid = error => error switch
        {
            PwaBackupStringError.Empty => "Paste the text copied from the web version.",
            PwaBackupStringError.UnknownVersion => "Please update the web version and copy the text again.",
            PwaBackupStringError.Checksum => "Part of the text seems to be missing. Please copy it again.",
            _ => "This text cannot be read. Nothing was changed.",
        },
    };

    public static BackupSectionTexts BackupSection() => new()
    {
        SectionTitle = "Backup",
        Hint = "Your records are stored only on this device. Make a backup to move to a new phone or to be safe if something happens.",
        ExportHeading = "Create a backup",
        ExportHint = "Save the backup file to Files, Google Drive, or another place you choose.",
        ExportButton = "Create backup",
        LastBackup = at => "Last backup: " + DisplayFormat.DateTime(at, TimeZoneInfo.Local, Language),
        NeverBackedUp = "No backup yet",
        RestoreHeading = "Restore",
        RestoreHint = "Choose a backup file. You can check its contents and then replace or merge your records.",
        RestoreButton = "Restore from backup",
        PwaHeading = "Move from the web version",
        PwaHint = "In the web version, copy the backup text and paste it here.",
        PwaPlaceholder = "Backup text from the web version",
        PwaImportButton = "Import",
        DeviceChangeHeading = "When you change phones",
        DeviceChangeSteps =
        [
            "On your old phone, tap \"Create backup\" and save the file.",
            "Move the file to your new phone (iCloud Drive, Google Drive, AirDrop, and so on).",
            "On your new phone, open this app and tap \"Restore from backup\".",
        ],
        ReminderTitle = "Make a backup?",
        ReminderText = "It has been a while since your last backup.",
        ReminderGo = "Back up",
        ReminderLater = "Later",
        OpenBackup = "Backup and restore",
        Back = "Back",
        StorageError = "Could not load the backup information.",
    };

    public static AboutTexts About() => new()
    {
        SectionTitle = "About this app",
        LocalOnly = "Your data is stored only on this device.",
        NotMedical = "This app is not a medical device and is not intended for diagnosis.",
        Version = (display, build) => $"Version {display} ({build})",
        LegalHeading = "Terms and privacy",
        TermsTitle = "Terms of Use",
        PrivacyTitle = "Privacy Policy",
        ContactHeading = "Contact",
        ContactButton = "Contact us by email",
        ContactSubject = "Un-deta inquiry",
        OpenFailedTitle = "Could not open",
        EmailUnavailable = address => "No mail app is available. Please write to " + address + ".",
        BrowserUnavailable = "Could not open the browser.",
        Ok = "OK",
        Back = "Back",
        LoadError = "Could not load the document.",
        OpenAbout = "About this app",
    };
}
