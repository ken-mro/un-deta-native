namespace UnDeta.Core.ViewModels;

/// <summary>
/// ホーム画面の文言（SPEC「機能」1〜3、「データは端末内のみ」）。
/// App が resx から作って渡す（Core の ViewModel は表示文字列を直書きしない）。
/// </summary>
public sealed record HomeTexts
{
    private readonly Func<DateOnly, string> _todayDate = null!;
    private readonly Func<int, string> _daysSince = null!;
    private readonly string _appTitle = null!;
    private readonly string _localOnly = null!;
    private readonly string _doneButton = null!;
    private readonly string _doneDescription = null!;
    private readonly string _littleButton = null!;
    private readonly string _littleDescription = null!;
    private readonly string _statusNone = null!;
    private readonly string _statusDone = null!;
    private readonly string _statusLittle = null!;
    private readonly string _undoToday = null!;
    private readonly string _storageError = null!;
    private readonly string _celebrationDone = null!;
    private readonly string _celebrationLittle = null!;

    /// <summary>アプリ名（画面の見出し）。</summary>
    public required string AppTitle { get => _appTitle; init => _appTitle = NotNull(value); }

    /// <summary>「データはこの端末の中だけに保存されます」。</summary>
    public required string LocalOnly { get => _localOnly; init => _localOnly = NotNull(value); }

    /// <summary>今日の日付（言語に合わせた表記）。</summary>
    public required Func<DateOnly, string> TodayDate { get => _todayDate; init => _todayDate = NotNull(value); }

    /// <summary>「出た」ボタンの文字。</summary>
    public required string DoneButton { get => _doneButton; init => _doneButton = NotNull(value); }

    /// <summary>「出た」ボタンの読み上げ。</summary>
    public required string DoneDescription { get => _doneDescription; init => _doneDescription = NotNull(value); }

    /// <summary>「ちょっと出た」ボタンの文字。</summary>
    public required string LittleButton { get => _littleButton; init => _littleButton = NotNull(value); }

    /// <summary>「ちょっと出た」ボタンの読み上げ。</summary>
    public required string LittleDescription { get => _littleDescription; init => _littleDescription = NotNull(value); }

    /// <summary>今日はまだ記録していない。</summary>
    public required string StatusNone { get => _statusNone; init => _statusNone = NotNull(value); }

    /// <summary>今日は「出た」を記録した。</summary>
    public required string StatusDone { get => _statusDone; init => _statusDone = NotNull(value); }

    /// <summary>今日は「ちょっと出た」を記録した。</summary>
    public required string StatusLittle { get => _statusLittle; init => _statusLittle = NotNull(value); }

    /// <summary>「前回の『出た』から N日」（単数／複数は App 側で書き分ける）。</summary>
    public required Func<int, string> DaysSince { get => _daysSince; init => _daysSince = NotNull(value); }

    /// <summary>「今日の記録を取り消す」。</summary>
    public required string UndoToday { get => _undoToday; init => _undoToday = NotNull(value); }

    /// <summary>記録を保存・読み込みできなかった。</summary>
    public required string StorageError { get => _storageError; init => _storageError = NotNull(value); }

    /// <summary>「出た」を押したときの演出の文字（「すっきり！」）。</summary>
    public required string CelebrationDone { get => _celebrationDone; init => _celebrationDone = NotNull(value); }

    /// <summary>「ちょっと出た」を押したときの演出の文字（「ちょっとすっきり」）。</summary>
    public required string CelebrationLittle { get => _celebrationLittle; init => _celebrationLittle = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
