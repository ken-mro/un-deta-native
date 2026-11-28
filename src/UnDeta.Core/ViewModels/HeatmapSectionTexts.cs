namespace UnDeta.Core.ViewModels;

/// <summary>
/// ヒートマップの欄の文言（SPEC「機能」5）。App が resx から作って渡す（Core は表示文字列を直書きしない）。
/// 読み上げのまとめの文言は <see cref="HeatmapTexts"/>（<see cref="HeatmapViewModel"/> が使う）。
/// </summary>
public sealed record HeatmapSectionTexts
{
    private const int DaysPerWeek = 7;

    private readonly string _sectionTitle = null!;
    private readonly string _hint = null!;
    private readonly string _infoButton = null!;
    private readonly Func<int, string> _monthLabel = null!;
    private readonly IReadOnlyList<string> _weekdayLabels = null!;
    private readonly string _legendDone = null!;
    private readonly string _legendLittle = null!;
    private readonly string _legendNone = null!;
    private readonly string _storageError = null!;
    private readonly Func<int, string> _yearTitle = null!;
    private readonly Func<int, int, string> _yearSummary = null!;
    private readonly string _previousYear = null!;
    private readonly string _nextYear = null!;

    /// <summary>欄の見出し（「これまでの記録」）。</summary>
    public required string SectionTitle { get => _sectionTitle; init => _sectionTitle = NotNull(value); }

    /// <summary>説明（見るだけで、修正はカレンダーから）。ⓘ の吹き出しで出す。</summary>
    public required string Hint { get => _hint; init => _hint = NotNull(value); }

    /// <summary>ⓘ ボタンの読み上げ（「説明」/「About this」）。</summary>
    public required string InfoButton { get => _infoButton; init => _infoButton = NotNull(value); }

    /// <summary>列の上の月の見出し（月の番号 1〜12）→「12月」/「Dec」。</summary>
    public required Func<int, string> MonthLabel { get => _monthLabel; init => _monthLabel = NotNull(value); }

    /// <summary>
    /// 行の左の曜日の見出し（日曜始まりでちょうど7つ。出さない行は空文字）。渡した配列は写して読み取り専用にする。
    /// </summary>
    public required IReadOnlyList<string> WeekdayLabels
    {
        get => _weekdayLabels;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Count != DaysPerWeek || value.Any(v => v is null))
            {
                throw new ArgumentException("曜日の見出しは7つ必要です。", nameof(value));
            }
            _weekdayLabels = Array.AsReadOnly(value.ToArray());
        }
    }

    /// <summary>凡例「出た」。</summary>
    public required string LegendDone { get => _legendDone; init => _legendDone = NotNull(value); }

    /// <summary>凡例「ちょっと出た」。</summary>
    public required string LegendLittle { get => _legendLittle; init => _legendLittle = NotNull(value); }

    /// <summary>凡例「未記録」。</summary>
    public required string LegendNone { get => _legendNone; init => _legendNone = NotNull(value); }

    /// <summary>記録を読み込めなかった。</summary>
    public required string StorageError { get => _storageError; init => _storageError = NotNull(value); }

    /// <summary>年の見出し（年）→「2026年」/「2026」。</summary>
    public required Func<int, string> YearTitle { get => _yearTitle; init => _yearTitle = NotNull(value); }

    /// <summary>その年の「出た」「ちょっと出た」の日数 →「出た N日（ちょっと M日）」。</summary>
    public required Func<int, int, string> YearSummary { get => _yearSummary; init => _yearSummary = NotNull(value); }

    /// <summary>‹ の読み上げ（「前の年」）。</summary>
    public required string PreviousYear { get => _previousYear; init => _previousYear = NotNull(value); }

    /// <summary>› の読み上げ（「次の年」）。</summary>
    public required string NextYear { get => _nextYear; init => _nextYear = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
