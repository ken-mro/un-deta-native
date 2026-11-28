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
    private readonly string _bulkStart = null!;
    private readonly string _bulkFinish = null!;
    private readonly string _bulkInstruction = null!;
    private readonly string _infoButton = null!;
    private readonly string _bulkDone = null!;
    private readonly string _bulkLittle = null!;
    private readonly string _bulkSelected = null!;
    private readonly Func<RecordStatus, RecordStatus, string> _bulkCellHint = null!;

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

    /// <summary>「まとめて記録」に入るボタン。</summary>
    public required string BulkStart { get => _bulkStart; init => _bulkStart = NotNull(value); }

    /// <summary>「まとめて記録」を終えるボタン（英語では記録の種類の「Done」と別の言葉にする）。</summary>
    public required string BulkFinish { get => _bulkFinish; init => _bulkFinish = NotNull(value); }

    /// <summary>「まとめて記録」の使い方（モード中に ⓘ の吹き出しで出し、入ったとき・吹き出しを開いたときに読み上げる）。</summary>
    public required string BulkInstruction { get => _bulkInstruction; init => _bulkInstruction = NotNull(value); }

    /// <summary>ⓘ ボタンの読み上げ（「説明」/「About this」）。</summary>
    public required string InfoButton { get => _infoButton; init => _infoButton = NotNull(value); }

    /// <summary>種類の選択「出た」。</summary>
    public required string BulkDone { get => _bulkDone; init => _bulkDone = NotNull(value); }

    /// <summary>種類の選択「ちょっと出た」。</summary>
    public required string BulkLittle { get => _bulkLittle; init => _bulkLittle = NotNull(value); }

    /// <summary>選んでいる種類のボタンの読み上げのヒント（「選択中」）。</summary>
    public required string BulkSelected { get => _bulkSelected; init => _bulkSelected = NotNull(value); }

    /// <summary>モード中のマスの読み上げのヒント（選んだ種類, そのマスの状態）→ タップで何が起きるか。</summary>
    public required Func<RecordStatus, RecordStatus, string> BulkCellHint
    {
        get => _bulkCellHint;
        init => _bulkCellHint = NotNull(value);
    }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
