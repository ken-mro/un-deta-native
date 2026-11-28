using System.Globalization;
using UnDeta.Core.Formatting;

namespace UnDeta.Core.Tests.Formatting;

/// <summary>
/// 表示用の書式（SPEC「多言語」: 日付・月の表記、曜日の見出しは言語に合わせる、日曜始まり、英語は 1 day / 2 days）。
/// 端末の ICU やカレンダー設定に左右されないことも固定する。
/// </summary>
public class DisplayFormatTests
{
    private const DisplayLanguage Ja = DisplayLanguage.Japanese;
    private const DisplayLanguage En = DisplayLanguage.English;

    // ---- 言語の決定（日本語なら日本語、それ以外は英語）----

    [Theory]
    [InlineData("ja", Ja)]
    [InlineData("ja-JP", Ja)]
    [InlineData("en", En)]
    [InlineData("en-US", En)]
    [InlineData("en-GB", En)]
    [InlineData("fr-FR", En)]
    [InlineData("zh-Hans", En)]
    [InlineData("ko-KR", En)]
    [InlineData("ar-SA", En)]
    public void LanguageOf_is_japanese_only_for_japanese(string name, DisplayLanguage expected) =>
        Assert.Equal(expected, DisplayFormat.LanguageOf(CultureInfo.GetCultureInfo(name)));

    [Fact]
    public void LanguageOf_invariant_culture_is_english() =>
        Assert.Equal(En, DisplayFormat.LanguageOf(CultureInfo.InvariantCulture));

    [Fact]
    public void LanguageOf_null_throws() =>
        Assert.Throws<ArgumentNullException>(() => DisplayFormat.LanguageOf(null!));

    // ---- 今日の日付（曜日つき）----

    [Theory]
    [InlineData(2026, 11, 27, Ja, "2026年11月27日（金）")]
    [InlineData(2026, 1, 4, Ja, "2026年1月4日（日）")]
    [InlineData(2024, 2, 29, Ja, "2024年2月29日（木）")]
    [InlineData(2026, 11, 27, En, "Friday, November 27, 2026")]
    [InlineData(2026, 1, 4, En, "Sunday, January 4, 2026")]
    [InlineData(2026, 5, 2, En, "Saturday, May 2, 2026")]
    [InlineData(2024, 2, 29, En, "Thursday, February 29, 2024")]
    public void LongDate_includes_weekday(int y, int m, int d, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.LongDate(new DateOnly(y, m, d), lang));

    // ---- 曜日なしの日付（バックアップの最初と最後の日付など）----

    [Theory]
    [InlineData(2026, 11, 27, Ja, "2026年11月27日")]
    [InlineData(2025, 12, 31, Ja, "2025年12月31日")]
    [InlineData(2026, 11, 27, En, "November 27, 2026")]
    [InlineData(2026, 3, 1, En, "March 1, 2026")]
    public void Date_without_weekday(int y, int m, int d, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.Date(new DateOnly(y, m, d), lang));

    // ---- カレンダーのマスの読み上げ・記録シート用（年なし、曜日つき）----

    [Theory]
    [InlineData(2026, 11, 27, Ja, "11月27日（金）")]
    [InlineData(2026, 6, 7, Ja, "6月7日（日）")]
    [InlineData(2026, 11, 27, En, "Friday, November 27")]
    [InlineData(2026, 6, 7, En, "Sunday, June 7")]
    public void MonthDay_with_weekday(int y, int m, int d, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.MonthDay(new DateOnly(y, m, d), lang));

    // ---- 月の見出し（SPEC: 「YYYY年M月」/「November 2026」）----

    [Theory]
    [InlineData(2026, 11, Ja, "2026年11月")]
    [InlineData(2026, 1, Ja, "2026年1月")]
    [InlineData(2026, 11, En, "November 2026")]
    [InlineData(2026, 1, En, "January 2026")]
    [InlineData(2026, 12, En, "December 2026")]
    public void MonthHeading(int y, int m, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.MonthHeading(y, m, lang));

    // ---- 月の短い表記（ヒートマップの月の見出し: 「12月」/「Dec」）----

    [Theory]
    [InlineData(1, Ja, "1月")]
    [InlineData(12, Ja, "12月")]
    [InlineData(1, En, "Jan")]
    [InlineData(5, En, "May")]
    [InlineData(9, En, "Sep")]
    [InlineData(12, En, "Dec")]
    public void ShortMonth(int month, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.ShortMonth(month, lang));

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void ShortMonth_rejects_out_of_range(int month) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.ShortMonth(month, En));

    [Fact]
    public void ShortMonth_ignores_current_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("Feb", DisplayFormat.ShortMonth(2, En));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void MonthHeading_from_month_key()
    {
        Assert.Equal("2026年9月", DisplayFormat.MonthHeading("2026-09", Ja));
        Assert.Equal("September 2026", DisplayFormat.MonthHeading("2026-09", En));
    }

    [Fact]
    public void MonthHeading_every_month_in_english()
    {
        string[] names =
        [
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December",
        ];
        for (var m = 1; m <= 12; m++)
        {
            Assert.Equal($"{names[m - 1]} 2026", DisplayFormat.MonthHeading(2026, m, En));
        }
    }

    // ---- 年の見出し（SPEC 5: 「YYYY年」/「2026」）----

    [Theory]
    [InlineData(2026, Ja, "2026年")]
    [InlineData(2024, Ja, "2024年")]
    [InlineData(2026, En, "2026")]
    [InlineData(1, En, "1")]
    [InlineData(9999, Ja, "9999年")]
    public void YearHeading(int y, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.YearHeading(y, lang));

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    [InlineData(-1)]
    public void YearHeading_out_of_range_throws(int y) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.YearHeading(y, Ja));

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(0, 1)]
    [InlineData(10000, 1)]
    public void MonthHeading_out_of_range_throws(int y, int m) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.MonthHeading(y, m, Ja));

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2026/11")]
    [InlineData("")]
    public void MonthHeading_invalid_key_throws(string key) =>
        Assert.Throws<FormatException>(() => DisplayFormat.MonthHeading(key, En));

    [Fact]
    public void MonthHeading_null_key_throws() =>
        Assert.Throws<FormatException>(() => DisplayFormat.MonthHeading((string)null!, En));

    // ---- 曜日の見出し（日曜始まりは共通）----

    [Fact]
    public void WeekdayHeaders_japanese_start_on_sunday() =>
        Assert.Equal(["日", "月", "火", "水", "木", "金", "土"], DisplayFormat.WeekdayHeaders(Ja));

    [Fact]
    public void WeekdayHeaders_english_start_on_sunday() =>
        Assert.Equal(["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"], DisplayFormat.WeekdayHeaders(En));

    [Fact]
    public void WeekdayHeaders_cannot_be_modified_by_callers()
    {
        var headers = DisplayFormat.WeekdayHeaders(Ja);
        Assert.False(headers is string[]);
        Assert.Equal("日", DisplayFormat.WeekdayHeaders(Ja)[0]);
    }

    [Theory]
    [InlineData(DayOfWeek.Sunday, Ja, "日曜日")]
    [InlineData(DayOfWeek.Wednesday, Ja, "水曜日")]
    [InlineData(DayOfWeek.Saturday, Ja, "土曜日")]
    [InlineData(DayOfWeek.Sunday, En, "Sunday")]
    [InlineData(DayOfWeek.Wednesday, En, "Wednesday")]
    [InlineData(DayOfWeek.Saturday, En, "Saturday")]
    public void WeekdayName_full_for_screen_readers(DayOfWeek day, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.WeekdayName(day, lang));

    [Fact]
    public void WeekdayName_out_of_range_throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.WeekdayName((DayOfWeek)7, En));

    // ---- 日時（最終バックアップ日時）----

    [Theory]
    [InlineData(Ja, "2026年11月27日 14:05")]
    [InlineData(En, "November 27, 2026, 2:05 PM")]
    public void DateTime_converts_utc_to_the_given_time_zone(DisplayLanguage lang, string expected)
    {
        var tokyo = TimeZoneInfo.CreateCustomTimeZone("test+9", TimeSpan.FromHours(9), "test+9", "test+9");
        var utc = new DateTimeOffset(2026, 11, 27, 5, 5, 30, TimeSpan.Zero);
        Assert.Equal(expected, DisplayFormat.DateTime(utc, tokyo, lang));
    }

    [Theory]
    [InlineData(0, 0, Ja, "2026年11月27日 0:00")]
    [InlineData(0, 0, En, "November 27, 2026, 12:00 AM")]
    [InlineData(12, 0, En, "November 27, 2026, 12:00 PM")]
    [InlineData(9, 7, Ja, "2026年11月27日 9:07")]
    [InlineData(9, 7, En, "November 27, 2026, 9:07 AM")]
    [InlineData(23, 59, Ja, "2026年11月27日 23:59")]
    [InlineData(23, 59, En, "November 27, 2026, 11:59 PM")]
    public void DateTime_hours_and_minutes(int h, int min, DisplayLanguage lang, string expected)
    {
        var utc = new DateTimeOffset(2026, 11, 27, h, min, 0, TimeSpan.Zero);
        Assert.Equal(expected, DisplayFormat.DateTime(utc, TimeZoneInfo.Utc, lang));
    }

    [Fact]
    public void DateTime_crosses_the_date_line_by_time_zone()
    {
        var minus5 = TimeZoneInfo.CreateCustomTimeZone("test-5", TimeSpan.FromHours(-5), "test-5", "test-5");
        var utc = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero);
        Assert.Equal("2025年12月31日 22:00", DisplayFormat.DateTime(utc, minus5, Ja));
        Assert.Equal("December 31, 2025, 10:00 PM", DisplayFormat.DateTime(utc, minus5, En));
    }

    [Fact]
    public void DateTime_null_time_zone_throws() =>
        Assert.Throws<ArgumentNullException>(
            () => DisplayFormat.DateTime(DateTimeOffset.UnixEpoch, null!, Ja));

    // ---- 単数／複数 ----

    [Theory]
    [InlineData(0, PluralCategory.Other)]
    [InlineData(1, PluralCategory.One)]
    [InlineData(2, PluralCategory.Other)]
    [InlineData(11, PluralCategory.Other)]
    [InlineData(21, PluralCategory.Other)]
    [InlineData(101, PluralCategory.Other)]
    public void Plural_english(int n, PluralCategory expected) =>
        Assert.Equal(expected, DisplayFormat.Plural(n, En));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Plural_japanese_has_no_singular(int n) =>
        Assert.Equal(PluralCategory.Other, DisplayFormat.Plural(n, Ja));

    [Theory]
    [InlineData(0, Ja, "0日")]
    [InlineData(1, Ja, "1日")]
    [InlineData(12, Ja, "12日")]
    [InlineData(365, Ja, "365日")]
    [InlineData(0, En, "0 days")]
    [InlineData(1, En, "1 day")]
    [InlineData(2, En, "2 days")]
    [InlineData(21, En, "21 days")]
    [InlineData(365, En, "365 days")]
    [InlineData(1000, En, "1000 days")]
    public void DayCount(int n, DisplayLanguage lang, string expected) =>
        Assert.Equal(expected, DisplayFormat.DayCount(n, lang));

    [Fact]
    public void Negative_counts_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.DayCount(-1, En));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.Plural(-1, Ja));
    }

    // ---- 不明な言語の値 ----

    [Fact]
    public void Unknown_language_value_throws()
    {
        var unknown = (DisplayLanguage)99;
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.LongDate(new DateOnly(2026, 1, 1), unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.MonthHeading(2026, 1, unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.WeekdayHeaders(unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayFormat.DayCount(1, unknown));
    }

    // ---- 端末の設定（現在のカルチャ・カレンダー）に左右されない ----

    [Theory]
    [InlineData("th-TH")] // 仏暦
    [InlineData("ar-SA")] // ヒジュラ暦・アラビア数字
    [InlineData("ja-JP")]
    [InlineData("fa-IR")]
    public void Output_does_not_depend_on_current_culture(string cultureName)
    {
        var saved = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            var date = new DateOnly(2026, 11, 27);
            Assert.Equal("2026年11月27日（金）", DisplayFormat.LongDate(date, Ja));
            Assert.Equal("Friday, November 27, 2026", DisplayFormat.LongDate(date, En));
            Assert.Equal("November 2026", DisplayFormat.MonthHeading(2026, 11, En));
            Assert.Equal("1000 days", DisplayFormat.DayCount(1000, En));
            Assert.Equal(
                "November 27, 2026, 2:05 PM",
                DisplayFormat.DateTime(new DateTimeOffset(2026, 11, 27, 14, 5, 0, TimeSpan.Zero), TimeZoneInfo.Utc, En));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved.CurrentCulture;
            CultureInfo.CurrentUICulture = saved.CurrentUICulture;
        }
    }
}
