using UnDeta.Core.Calendar;

namespace UnDeta.Core.Tests.Calendar;

public class WeekdayHeaderFitTests
{
    private static readonly string[] English = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
    private static readonly string[] Japanese = ["日", "月", "火", "水", "木", "金", "土"];

    // 1文字 = 10 の幅とみなす測り方
    private static double TenPerChar(string s) => s.Length * 10;

    [Fact]
    public void Keeps_the_headers_when_all_fit()
    {
        var result = WeekdayHeaderFit.Choose(English, columnWidth: 30, TenPerChar);
        Assert.Equal(English, result);
    }

    [Fact]
    public void Uses_the_first_letter_of_each_when_any_would_wrap()
    {
        var result = WeekdayHeaderFit.Choose(English, columnWidth: 29.9, TenPerChar);
        Assert.Equal(["S", "M", "T", "W", "T", "F", "S"], result);
    }

    [Fact]
    public void Only_the_widest_header_decides()
    {
        // "Wed" だけ広い測り方でも、全部まとめて短くする（列で長さがそろう）
        var result = WeekdayHeaderFit.Choose(English, columnWidth: 30, s => s == "Wed" ? 31 : 20);
        Assert.Equal(["S", "M", "T", "W", "T", "F", "S"], result);
    }

    [Fact]
    public void Single_character_headers_stay_as_they_are()
    {
        var result = WeekdayHeaderFit.Choose(Japanese, columnWidth: 5, TenPerChar);
        Assert.Equal(Japanese, result);
    }

    [Fact]
    public void Shortening_keeps_surrogate_pairs_and_combined_characters_whole()
    {
        string[] headers = ["𠮷曜", "éx", "Mon", "Tue", "Wed", "Thu", "Fri"];
        var result = WeekdayHeaderFit.Choose(headers, columnWidth: 1, TenPerChar);
        Assert.Equal("𠮷", result[0]);
        Assert.Equal("é", result[1]);
    }

    [Fact]
    public void Unknown_width_keeps_the_headers()
    {
        // レイアウト前（幅 0 以下・NaN）は判断しない
        Assert.Equal(English, WeekdayHeaderFit.Choose(English, columnWidth: 0, TenPerChar));
        Assert.Equal(English, WeekdayHeaderFit.Choose(English, columnWidth: double.NaN, TenPerChar));
    }

    [Fact]
    public void Column_width_comes_from_the_grid_width_and_spacing()
    {
        Assert.Equal(40, WeekdayHeaderFit.ColumnWidth(gridWidth: 304, columnSpacing: 4, columns: 7), 10);
        Assert.Equal(0, WeekdayHeaderFit.ColumnWidth(gridWidth: 10, columnSpacing: 4, columns: 7));
        Assert.Equal(0, WeekdayHeaderFit.ColumnWidth(gridWidth: double.NaN, columnSpacing: 4, columns: 7));
    }

    [Fact]
    public void Rejects_bad_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => WeekdayHeaderFit.Choose(null!, 10, TenPerChar));
        Assert.Throws<ArgumentNullException>(() => WeekdayHeaderFit.Choose(English, 10, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeekdayHeaderFit.ColumnWidth(100, 4, 0));
    }

    [Fact]
    public void Result_is_a_new_read_only_list()
    {
        var result = WeekdayHeaderFit.Choose(English, columnWidth: 30, TenPerChar);
        Assert.NotSame(English, result);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)result)[0] = "x");
    }
}
