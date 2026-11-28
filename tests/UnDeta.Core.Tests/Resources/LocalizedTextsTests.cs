using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.Resources;

/// <summary>
/// ViewModel に渡す文言を resx（AppResources）から作る <see cref="LocalizedTexts"/> のテストと、
/// アプリ本体（XAML・C#）に表示文字列を直書きしていないことの検査。
/// </summary>
public sealed partial class LocalizedTextsTests
{
    private static readonly CultureInfo Ja = CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly DateOnly Day = new(2026, 11, 27);

    public static TheoryData<string> Cultures() => new("ja-JP", "en-US", "fr-FR", "ja", "en");

    private static object[] AllTexts(CultureInfo culture) =>
    [
        LocalizedTexts.Home(culture),
        LocalizedTexts.CalendarView(culture),
        LocalizedTexts.Calendar(culture),
        LocalizedTexts.Heatmap(culture),
        LocalizedTexts.HeatmapSection(culture),
        LocalizedTexts.Backup(culture),
        LocalizedTexts.BackupSection(culture),
        LocalizedTexts.About(culture),
    ];

    // ---- 文言は resx から言語に合わせて引く ----

    [Fact]
    public void ホームの文言は日本語と英語で引ける()
    {
        var ja = LocalizedTexts.Home(Ja);
        var en = LocalizedTexts.Home(En);

        Assert.Equal("うん、出た。", ja.AppTitle);
        Assert.Equal("出た", ja.DoneButton);
        Assert.Equal("ちょっと出た", ja.LittleButton);
        Assert.Equal("すっきり！", ja.CelebrationDone);
        Assert.Equal("2026年11月27日（金）", ja.TodayDate(Day));
        Assert.Equal("前回の「出た」から3日", ja.DaysSince(3));

        Assert.Equal("Un-deta", en.AppTitle);
        Assert.Equal("Done", en.DoneButton);
        Assert.Equal("A little", en.LittleButton);
        Assert.Equal("Friday, November 27, 2026", en.TodayDate(Day));
        Assert.Equal("1 day since the last time", en.DaysSince(1));
        Assert.Equal("2 days since the last time", en.DaysSince(2));
    }

    [Fact]
    public void 日本語以外は英語になる()
    {
        Assert.Equal(LocalizedTexts.Home(En).AppTitle, LocalizedTexts.Home(Fr).AppTitle);
        Assert.Equal(LocalizedTexts.Home(En).DaysSince(2), LocalizedTexts.Home(Fr).DaysSince(2));
        Assert.Equal(LocalizedTexts.About(En).NotMedical, LocalizedTexts.About(Fr).NotMedical);
    }

    [Fact]
    public void 引数なしは現在のUIカルチャで引く()
    {
        var saved = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = Ja;
            Assert.Equal("出た", LocalizedTexts.Home().DoneButton);
            CultureInfo.CurrentUICulture = En;
            Assert.Equal("Done", LocalizedTexts.Home().DoneButton);
        }
        finally
        {
            CultureInfo.CurrentUICulture = saved;
        }
    }

    [Fact]
    public void 作ったあとにUIカルチャが変わっても作ったときの言語のまま()
    {
        var saved = CultureInfo.CurrentUICulture;
        try
        {
            var ja = LocalizedTexts.Home(Ja);
            CultureInfo.CurrentUICulture = En;
            Assert.Equal("前回の「出た」から3日", ja.DaysSince(3));
        }
        finally
        {
            CultureInfo.CurrentUICulture = saved;
        }
    }

    [Fact]
    public void カレンダーの文言()
    {
        var ja = LocalizedTexts.CalendarView(Ja);
        var en = LocalizedTexts.CalendarView(En);

        Assert.Equal("カレンダー", ja.SectionTitle);
        Assert.Equal("2026年11月", ja.MonthTitle(2026, 11));
        Assert.Equal("出た 5日（ちょっと 1日）", ja.MonthSummary(5, 1));
        Assert.Equal(["日", "月", "火", "水", "木", "金", "土"], ja.WeekdayHeaders);
        Assert.Equal("2026年11月27日（金）、ちょっと出た", ja.DayDescription(Day, RecordStatus.Little, false));
        Assert.Equal("2026年11月27日（金）、未記録、今日", ja.DayDescription(Day, RecordStatus.None, true));

        Assert.Equal("November 2026", en.MonthTitle(2026, 11));
        Assert.Equal("Done 1 day (a little: 2 days)", en.MonthSummary(1, 2));
        Assert.Equal("Friday, November 27, 2026, Done, today", en.DayDescription(Day, RecordStatus.Done, true));
    }

    [Fact]
    public void まとめて記録の文言()
    {
        var ja = LocalizedTexts.CalendarView(Ja);
        var en = LocalizedTexts.CalendarView(En);

        Assert.Equal("まとめて記録", ja.BulkStart);
        Assert.Equal("完了", ja.BulkFinish);
        Assert.Equal("出た", ja.BulkDone);
        Assert.Equal("ちょっと出た", ja.BulkLittle);
        Assert.Equal("選択中", ja.BulkSelected);
        Assert.Contains("なぞる", ja.BulkInstruction);
        Assert.Equal("タップで「ちょっと出た」を記録", ja.BulkCellHint(RecordStatus.Little, RecordStatus.None));
        Assert.Equal("タップで「出た」を記録", ja.BulkCellHint(RecordStatus.Done, RecordStatus.Little));
        Assert.Equal("タップで記録を消す", ja.BulkCellHint(RecordStatus.Done, RecordStatus.Done));

        Assert.Equal("Mark several days", en.BulkStart);
        // 英語の「Done」は記録の種類なので、モードを抜けるボタンは別の言葉にする
        Assert.Equal("Finish", en.BulkFinish);
        Assert.NotEqual(en.BulkDone, en.BulkFinish);
        Assert.Equal("Done", en.BulkDone);
        Assert.Equal("A little", en.BulkLittle);
        Assert.Equal("Selected", en.BulkSelected);
        Assert.Equal("Tap to record \u201CA little\u201D", en.BulkCellHint(RecordStatus.Little, RecordStatus.Done));
        Assert.Equal("Tap to clear the record", en.BulkCellHint(RecordStatus.Little, RecordStatus.Little));
    }

    [Fact]
    public void 記録シートの文言()
    {
        var ja = LocalizedTexts.Calendar(Ja);
        var en = LocalizedTexts.Calendar(En);

        Assert.Equal("2026年11月27日（金）", ja.Title(Day));
        Assert.Equal("出た", ja.Done);
        Assert.Equal("ちょっと出た", ja.Little);
        Assert.Equal("記録を消す", ja.Clear);
        Assert.Equal("キャンセル", ja.Cancel);
        Assert.Equal("Clear record", en.Clear);

        // 演出の文字はホームと同じ
        Assert.Equal(LocalizedTexts.Home(Ja).CelebrationDone, ja.CelebrationDone);
        Assert.Equal(LocalizedTexts.Home(Ja).CelebrationLittle, ja.CelebrationLittle);
        Assert.Equal(LocalizedTexts.Home(En).CelebrationDone, en.CelebrationDone);
        Assert.Equal(LocalizedTexts.Home(En).CelebrationLittle, en.CelebrationLittle);

        // 記録済みのボタンの読み上げ
        Assert.Equal("出た（記録済み）", ja.Recorded(ja.Done));
        Assert.Equal("A little (recorded)", en.Recorded(en.Little));
    }

    [Fact]
    public void ヒートマップの文言()
    {
        // 読み上げのまとめ（SPEC 5 の改訂: 「YYYY年に『出た』日: N日（ちょっと M日）」、英語は単数／複数を書き分ける）
        Assert.Equal("2026年に「出た」日: 10日（ちょっと 2日）", LocalizedTexts.Heatmap(Ja).Summary(2026, 10, 2));
        Assert.Equal("Days with Done in 2026: 1 day (a little: 0 days)", LocalizedTexts.Heatmap(En).Summary(2026, 1, 0));
        Assert.Equal("Days with Done in 2024: 2 days (a little: 1 day)", LocalizedTexts.Heatmap(En).Summary(2024, 2, 1));

        var ja = LocalizedTexts.HeatmapSection(Ja);
        var en = LocalizedTexts.HeatmapSection(En);
        Assert.Equal("これまでの記録", ja.SectionTitle);
        // 年の見出しと、その年の「出た N日（ちょっと M日）」（カレンダーの月のまとめと同じ形）
        Assert.Equal("2026年", ja.YearTitle(2026));
        Assert.Equal("2026", en.YearTitle(2026));
        Assert.Equal("出た 10日（ちょっと 2日）", ja.YearSummary(10, 2));
        Assert.Equal("Done 1 day (a little: 0 days)", en.YearSummary(1, 0));
        Assert.Equal(LocalizedTexts.CalendarView(Ja).MonthSummary(3, 4), ja.YearSummary(3, 4));
        Assert.Equal(LocalizedTexts.CalendarView(En).MonthSummary(3, 4), en.YearSummary(3, 4));
        Assert.Equal("前の年", ja.PreviousYear);
        Assert.Equal("次の年", ja.NextYear);
        Assert.Equal("Previous year", en.PreviousYear);
        Assert.Equal("Next year", en.NextYear);
        Assert.Equal("12月", ja.MonthLabel(12));
        Assert.Equal("Dec", en.MonthLabel(12));
        Assert.Equal(["", "月", "", "水", "", "金", ""], ja.WeekdayLabels);
        Assert.Equal(["", "Mon", "", "Wed", "", "Fri", ""], en.WeekdayLabels);
        Assert.Equal("未記録", ja.LegendNone);
        Assert.Equal("Not recorded", en.LegendNone);
    }

    [Fact]
    public void バックアップの文言()
    {
        var ja = LocalizedTexts.Backup(Ja);
        var en = LocalizedTexts.Backup(En);

        Assert.Equal("上書きする", ja.Overwrite);
        Assert.Equal("4件（2026年11月1日〜2026年11月27日）", ja.RestoreSummary(4, new DateOnly(2026, 11, 1), Day));
        Assert.Equal("0件", ja.RestoreSummary(0, null, null));
        Assert.Equal("1 record (November 1, 2026 - November 27, 2026)", en.RestoreSummary(1, new DateOnly(2026, 11, 1), Day));
        Assert.Equal("3 records", en.RestoreSummary(3, null, null));
        Assert.Equal("2日分の記録が食い違っています。どちらを残しますか？", ja.ConflictSummary(2));
        Assert.Equal("1 day have different records. Which should be kept?", en.ConflictSummary(1));
        Assert.Equal(
            "新しいバージョンで作られたバックアップです。アプリを最新にしてください。記録は変更していません。",
            ja.ValidationFailed(BackupError.NewerSchemaVersion));
        Assert.Equal(
            "このファイルはバックアップとして使えません。記録は変更していません。",
            ja.ValidationFailed(BackupError.ChecksumMismatch));
        Assert.Equal("Web 版でコピーした文字列を貼り付けてください。", ja.PwaStringInvalid(PwaBackupStringError.Empty));
        Assert.Equal(
            "Part of the text seems to be missing. Please copy it again.",
            en.PwaStringInvalid(PwaBackupStringError.Checksum));
    }

    [Fact]
    public void バックアップ画面の文言()
    {
        var ja = LocalizedTexts.BackupSection(Ja);

        Assert.Equal("バックアップ", ja.SectionTitle);
        Assert.Equal(3, ja.DeviceChangeSteps.Count);
        Assert.StartsWith("古い端末で", ja.DeviceChangeSteps[0], StringComparison.Ordinal);
        Assert.Equal("戻る", ja.Back);
        var at = new DateTimeOffset(2026, 11, 27, 5, 5, 0, TimeSpan.Zero);
        Assert.StartsWith("最後のバックアップ: 2026年11月27日", ja.LastBackup(at), StringComparison.Ordinal);
        Assert.StartsWith("Last backup: November 27, 2026", LocalizedTexts.BackupSection(En).LastBackup(at), StringComparison.Ordinal);
    }

    [Fact]
    public void このアプリについての文言()
    {
        var ja = LocalizedTexts.About(Ja);
        var en = LocalizedTexts.About(En);

        Assert.Equal("このアプリについて", ja.SectionTitle);
        Assert.Equal("このアプリは医療機器ではありません。診断などを目的としません。", ja.NotMedical);
        Assert.Equal("バージョン 1.0（3）", ja.Version("1.0", "3"));
        Assert.Equal("Version 1.0 (3)", en.Version("1.0", "3"));
        Assert.Equal("メールアプリが見つかりません。a@example.com までご連絡ください。", ja.EmailUnavailable("a@example.com"));
        Assert.Equal("OK", ja.Ok);
        Assert.Equal("戻る", ja.Back);
        Assert.Equal("このアプリについて", ja.OpenAbout);
    }

    // ---- 全部の文言が埋まっていて、日本語なら日本語・英語なら日本語なし ----

    [Theory]
    [MemberData(nameof(Cultures))]
    public void 文字列の文言はすべて空でない(string name)
    {
        foreach (var texts in AllTexts(CultureInfo.GetCultureInfo(name)))
        {
            foreach (var (prop, value) in StringValues(texts))
            {
                Assert.False(string.IsNullOrWhiteSpace(value), $"{texts.GetType().Name}.{prop} が空");
            }
        }
    }

    [Fact]
    public void 英語の文言に日本語が混ざらない()
    {
        foreach (var texts in AllTexts(En))
        {
            foreach (var (prop, value) in StringValues(texts))
            {
                Assert.DoesNotMatch(JapanesePattern(), value);
            }
        }
    }

    [Fact]
    public void 日本語の文言は英語と違う()
    {
        var ja = AllTexts(Ja);
        var en = AllTexts(En);
        for (var i = 0; i < ja.Length; i++)
        {
            var jaValues = StringValues(ja[i]).ToDictionary(p => p.Prop, p => p.Value);
            foreach (var (prop, value) in StringValues(en[i]))
            {
                // 「OK」だけは日本語でも同じ
                if (value == "OK")
                {
                    continue;
                }

                Assert.NotEqual(value, jaValues[prop]);
            }
        }
    }

    private static IEnumerable<(string Prop, string Value)> StringValues(object texts)
    {
        foreach (var prop in texts.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.Name == "EqualityContract")
            {
                continue;
            }

            var value = prop.GetValue(texts);
            if (value is string s)
            {
                yield return (prop.Name, s);
            }
            else if (value is IEnumerable list and not string)
            {
                var i = 0;
                foreach (var item in list)
                {
                    // ヒートマップの曜日の行は、見出しを出さない行が空文字
                    if (item is string s2 && s2.Length > 0)
                    {
                        yield return ($"{prop.Name}[{i}]", s2);
                    }

                    i++;
                }
            }
        }
    }

    // ---- アプリ本体に表示文字列を直書きしない ----

    private static IEnumerable<string> AppFiles(string pattern)
    {
        var app = RepoFiles.PathOf("src/UnDeta.App");
        return Directory.EnumerateFiles(app, pattern, SearchOption.AllDirectories)
            .Where(path =>
            {
                var rel = Path.GetRelativePath(app, path).Replace(Path.DirectorySeparatorChar, '/');
                return !rel.StartsWith("bin/", StringComparison.Ordinal) && !rel.StartsWith("obj/", StringComparison.Ordinal);
            });
    }

    [Fact]
    public void アプリ本体に仮の文言クラスが残っていない()
    {
        Assert.False(File.Exists(RepoFiles.PathOf("src/UnDeta.App/Texts/AppTexts.cs")), "AppTexts.cs は LocalizedTexts（Core）に置き換える");
        Assert.DoesNotContain(AppFiles("*.cs"), path => File.ReadAllText(path).Contains("AppTexts.", StringComparison.Ordinal));
    }

    [Fact]
    public void XAMLの表示用の属性はバインディングか記号だけ()
    {
        foreach (var path in AppFiles("*.xaml"))
        {
            var text = XmlComment().Replace(File.ReadAllText(path), "");
            foreach (Match m in XamlDisplayAttribute().Matches(text))
            {
                var value = m.Groups["value"].Value;
                if (value.StartsWith('{'))
                {
                    continue;
                }

                // 「‹ ›」などの記号（文字エンティティ）だけは許す。文字（英字・かな・漢字）は resx に置く
                var decoded = System.Net.WebUtility.HtmlDecode(value);
                Assert.False(
                    decoded.Any(char.IsLetter),
                    $"{Path.GetFileName(path)}: {m.Groups["name"].Value}=\"{value}\" は resx に置く");
            }
        }
    }

    [Fact]
    public void CSharpで表示用のプロパティに文字列リテラルを入れない()
    {
        foreach (var path in AppFiles("*.cs"))
        {
            var text = File.ReadAllText(path);
            foreach (Match m in CSharpDisplayLiteral().Matches(text))
            {
                Assert.Fail($"{Path.GetFileName(path)}: {m.Value} は resx に置く");
            }
        }
    }

    [GeneratedRegex(@"[぀-ヿ一-鿿]")]
    private static partial Regex JapanesePattern();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XmlComment();

    [GeneratedRegex(
        @"\s(?<name>Text|Title|Placeholder|SemanticProperties\.Description|SemanticProperties\.Hint|AutomationProperties\.Name|AutomationProperties\.HelpText|ToolTipProperties\.Text)=""(?<value>[^""]*)""")]
    private static partial Regex XamlDisplayAttribute();

    [GeneratedRegex(
        @"\b(Text|Title|Placeholder|Description|Hint|Name|HelpText)\s*=\s*\$?""[^""]*[A-Za-z぀-ヿ一-鿿][^""]*""|Set(Description|Hint)\([^;]*,\s*\$?""[^""]+""|Display(Alert|ActionSheet|PromptAsync|AlertAsync|ActionSheetAsync)\([^;]*""[^""]*[A-Za-z][^""]*""")]
    private static partial Regex CSharpDisplayLiteral();
}
