using System.Collections.ObjectModel;
using System.Globalization;
using UnDeta.Core.Calendar;

namespace UnDeta.Core.Formatting;

/// <summary>
/// 表示用の書式（SPEC「多言語」: 日付・月の表記、曜日の見出しは言語に合わせる。日曜始まりは共通。英語は 1 day / 2 days）。
/// 端末の ICU のデータや現在のカルチャ（仏暦・ヒジュラ暦・アラビア数字など）に左右されないよう、
/// 月名・曜日名は自前の表を使い、数字は ASCII のグレゴリオ暦で書く。
/// 文中に入る文言（「前回の『出た』から」など）は resx 側で、ここは日付・月・曜日・日数の部品だけを作る。
/// </summary>
public static class DisplayFormat
{
    private static readonly string[] EnglishMonths =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    private static readonly string[] EnglishWeekdays =
    [
        "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday",
    ];

    private static readonly string[] JapaneseWeekdayShort = ["日", "月", "火", "水", "木", "金", "土"];

    private static readonly ReadOnlyCollection<string> JapaneseHeaders = Array.AsReadOnly(JapaneseWeekdayShort);

    private static readonly ReadOnlyCollection<string> EnglishHeaders =
        Array.AsReadOnly(EnglishWeekdays.Select(name => name[..3]).ToArray());

    private static CultureInfo Inv => CultureInfo.InvariantCulture;

    /// <summary>カルチャ（端末の UI 言語）から表示の言語を決める。日本語（ja、ja-JP など）だけ日本語、ほかは英語。</summary>
    public static DisplayLanguage LanguageOf(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return string.Equals(culture.TwoLetterISOLanguageName, "ja", StringComparison.OrdinalIgnoreCase)
            ? DisplayLanguage.Japanese
            : DisplayLanguage.English;
    }

    /// <summary>曜日つきの日付（ホームの今日の日付）。「2026年11月27日（金）」/「Friday, November 27, 2026」。</summary>
    public static string LongDate(DateOnly date, DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => string.Create(Inv, $"{date.Year}年{date.Month}月{date.Day}日（{JapaneseWeekdayShort[(int)date.DayOfWeek]}）"),
        DisplayLanguage.English => string.Create(Inv, $"{EnglishWeekdays[(int)date.DayOfWeek]}, {EnglishMonths[date.Month - 1]} {date.Day}, {date.Year}"),
        _ => throw UnknownLanguage(language),
    };

    /// <summary>曜日なしの日付（バックアップの最初と最後の日付など）。「2026年11月27日」/「November 27, 2026」。</summary>
    public static string Date(DateOnly date, DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => string.Create(Inv, $"{date.Year}年{date.Month}月{date.Day}日"),
        DisplayLanguage.English => string.Create(Inv, $"{EnglishMonths[date.Month - 1]} {date.Day}, {date.Year}"),
        _ => throw UnknownLanguage(language),
    };

    /// <summary>年なし・曜日つきの日付（カレンダーのマスの読み上げ、記録シート）。「11月27日（金）」/「Friday, November 27」。</summary>
    public static string MonthDay(DateOnly date, DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => string.Create(Inv, $"{date.Month}月{date.Day}日（{JapaneseWeekdayShort[(int)date.DayOfWeek]}）"),
        DisplayLanguage.English => string.Create(Inv, $"{EnglishWeekdays[(int)date.DayOfWeek]}, {EnglishMonths[date.Month - 1]} {date.Day}"),
        _ => throw UnknownLanguage(language),
    };

    /// <summary>
    /// 月の見出し。「2026年11月」/「November 2026」。
    /// 年が 1〜9999、月が 1〜12 の外なら <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static string MonthHeading(int year, int month, DisplayLanguage language)
    {
        MonthKey.EnsureRange(year, month);
        return language switch
        {
            DisplayLanguage.Japanese => string.Create(Inv, $"{year}年{month}月"),
            DisplayLanguage.English => string.Create(Inv, $"{EnglishMonths[month - 1]} {year}"),
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>
    /// 年の見出し（ヒートマップ）。「2026年」/「2026」。年が 1〜9999 の外なら <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static string YearHeading(int year, DisplayLanguage language)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        return language switch
        {
            DisplayLanguage.Japanese => string.Create(Inv, $"{year}年"),
            DisplayLanguage.English => year.ToString(Inv),
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>
    /// 月の短い表記（ヒートマップの月の見出し）。「12月」/「Dec」。
    /// 月が 1〜12 の外なら <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static string ShortMonth(int month, DisplayLanguage language)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);
        return language switch
        {
            DisplayLanguage.Japanese => string.Create(Inv, $"{month}月"),
            DisplayLanguage.English => EnglishMonths[month - 1][..3],
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>月キー（YYYY-MM）から月の見出しを作る。不正な月キーなら <see cref="FormatException"/>。</summary>
    public static string MonthHeading(string monthKey, DisplayLanguage language)
    {
        var (year, month) = MonthKey.Parse(monthKey);
        return MonthHeading(year, month, language);
    }

    /// <summary>カレンダーの曜日の見出し（日曜始まり、7つ）。「日〜土」/「Sun〜Sat」。</summary>
    public static IReadOnlyList<string> WeekdayHeaders(DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => JapaneseHeaders,
        DisplayLanguage.English => EnglishHeaders,
        _ => throw UnknownLanguage(language),
    };

    /// <summary>曜日の正式名（読み上げ用）。「日曜日」/「Sunday」。</summary>
    public static string WeekdayName(DayOfWeek day, DisplayLanguage language)
    {
        if (day is < DayOfWeek.Sunday or > DayOfWeek.Saturday)
        {
            throw new ArgumentOutOfRangeException(nameof(day), "曜日の範囲を超えています。");
        }

        return language switch
        {
            DisplayLanguage.Japanese => JapaneseWeekdayShort[(int)day] + "曜日",
            DisplayLanguage.English => EnglishWeekdays[(int)day],
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>
    /// 日時（最終バックアップ日時など）。時刻を指定のタイムゾーン（通常は端末）に直して書く。
    /// 「2026年11月27日 14:05」/「November 27, 2026, 2:05 PM」。
    /// </summary>
    public static string DateTime(DateTimeOffset instant, TimeZoneInfo timeZone, DisplayLanguage language)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var local = TimeZoneInfo.ConvertTime(instant, timeZone);
        var date = DateOnly.FromDateTime(local.DateTime);
        return language switch
        {
            DisplayLanguage.Japanese => string.Create(Inv, $"{Date(date, language)} {local.Hour}:{local.Minute:D2}"),
            DisplayLanguage.English => string.Create(
                Inv,
                $"{Date(date, language)}, {((local.Hour + 11) % 12) + 1}:{local.Minute:D2} {(local.Hour < 12 ? "AM" : "PM")}"),
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>単数／複数の区分。英語は 1 だけ単数、日本語は常に <see cref="PluralCategory.Other"/>。負の数は不可。</summary>
    public static PluralCategory Plural(int count, DisplayLanguage language)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return language switch
        {
            DisplayLanguage.Japanese => PluralCategory.Other,
            DisplayLanguage.English => count == 1 ? PluralCategory.One : PluralCategory.Other,
            _ => throw UnknownLanguage(language),
        };
    }

    /// <summary>日数。「N日」/「1 day」「N days」。負の数は不可。</summary>
    public static string DayCount(int count, DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => string.Create(Inv, $"{NonNegative(count)}日"),
        DisplayLanguage.English => string.Create(
            Inv,
            $"{NonNegative(count)} {(Plural(count, language) == PluralCategory.One ? "day" : "days")}"),
        _ => throw UnknownLanguage(language),
    };

    private static int NonNegative(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return count;
    }

    private static ArgumentOutOfRangeException UnknownLanguage(DisplayLanguage language) =>
        new(nameof(language), "未知の表示言語です。");
}
