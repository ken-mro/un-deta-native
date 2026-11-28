using UnDeta.Core.Records;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// カレンダー画面の文言（SPEC「機能」4）。App が resx から作って渡す（Core の ViewModel は表示文字列を直書きしない）。
/// 日付をタップしたときの記録シートの文言は <see cref="CalendarEditTexts"/>。
/// </summary>
public sealed record CalendarTexts
{
    private const int DaysPerWeek = 7;

    private readonly string _sectionTitle = null!;
    private readonly Func<int, int, string> _monthTitle = null!;
    private readonly Func<int, int, string> _monthSummary = null!;
    private readonly string _previousMonth = null!;
    private readonly string _nextMonth = null!;
    private readonly IReadOnlyList<string> _weekdayHeaders = null!;
    private readonly Func<DateOnly, RecordStatus, bool, string> _dayDescription = null!;
    private readonly string _storageError = null!;

    /// <summary>欄の見出し（「カレンダー」）。</summary>
    public required string SectionTitle { get => _sectionTitle; init => _sectionTitle = NotNull(value); }

    /// <summary>月の見出し（年, 月）→「2026年11月」/「November 2026」。</summary>
    public required Func<int, int, string> MonthTitle { get => _monthTitle; init => _monthTitle = NotNull(value); }

    /// <summary>その月のまとめ（「出た」の日数, 「ちょっと出た」の日数）→「出た N日（ちょっと M日）」。</summary>
    public required Func<int, int, string> MonthSummary { get => _monthSummary; init => _monthSummary = NotNull(value); }

    /// <summary>「前の月」ボタンの読み上げ。</summary>
    public required string PreviousMonth { get => _previousMonth; init => _previousMonth = NotNull(value); }

    /// <summary>「次の月」ボタンの読み上げ。</summary>
    public required string NextMonth { get => _nextMonth; init => _nextMonth = NotNull(value); }

    /// <summary>日曜始まりの曜日の見出し（ちょうど7つ）。渡した配列は写して読み取り専用にする。</summary>
    public required IReadOnlyList<string> WeekdayHeaders
    {
        get => _weekdayHeaders;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Count != DaysPerWeek || value.Any(v => v is null))
            {
                throw new ArgumentException("曜日の見出しは7つ必要です。", nameof(value));
            }
            _weekdayHeaders = Array.AsReadOnly(value.ToArray());
        }
    }

    /// <summary>マスの読み上げ（日付, 状態, 今日か）。</summary>
    public required Func<DateOnly, RecordStatus, bool, string> DayDescription
    {
        get => _dayDescription;
        init => _dayDescription = NotNull(value);
    }

    /// <summary>記録を保存・読み込みできなかった。</summary>
    public required string StorageError { get => _storageError; init => _storageError = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
