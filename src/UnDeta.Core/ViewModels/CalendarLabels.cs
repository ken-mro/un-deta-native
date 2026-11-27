using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// カレンダー画面に出す文字とマス（月の見出し・その月のまとめ・曜日・マスの位置と読み上げ）。
/// <see cref="CalendarViewModel"/> の状態から作り、表示中のカレンダーが変わったら作り直して通知する。
/// 画面はこれを BindingContext にし、操作は <see cref="Calendar"/> のコマンドを、固定の文言は <see cref="Texts"/> を使う。
/// </summary>
public sealed class CalendarLabels : ObservableObject, IDisposable
{
    private string _monthTitle;
    private string _monthSummary;
    private IReadOnlyList<CalendarCell> _cells;
    private int _rowCount;
    private bool _disposed;

    public CalendarLabels(CalendarViewModel calendar, CalendarTexts texts)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(texts);

        Calendar = calendar;
        Texts = texts;
        _monthTitle = MakeMonthTitle();
        _monthSummary = MakeMonthSummary();
        _cells = MakeCells();
        _rowCount = calendar.Weeks.Count;
        calendar.PropertyChanged += OnCalendarChanged;
    }

    public CalendarViewModel Calendar { get; }

    public CalendarTexts Texts { get; }

    /// <summary>日曜始まりの曜日の見出し。</summary>
    public IReadOnlyList<string> WeekdayHeaders => Texts.WeekdayHeaders;

    /// <summary>月の見出し。</summary>
    public string MonthTitle
    {
        get => _monthTitle;
        private set => SetProperty(ref _monthTitle, value);
    }

    /// <summary>その月の「出た N日（ちょっと M日）」。</summary>
    public string MonthSummary
    {
        get => _monthSummary;
        private set => SetProperty(ref _monthSummary, value);
    }

    /// <summary>その月の日のマス（1日から順。空きマスは含まない）。</summary>
    public IReadOnlyList<CalendarCell> Cells
    {
        get => _cells;
        private set => SetProperty(ref _cells, value);
    }

    /// <summary>週の行数（4〜6）。</summary>
    public int RowCount
    {
        get => _rowCount;
        private set => SetProperty(ref _rowCount, value);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Calendar.PropertyChanged -= OnCalendarChanged;
    }

    private void OnCalendarChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CalendarViewModel.Calendar) or null or "")
        {
            MonthTitle = MakeMonthTitle();
            MonthSummary = MakeMonthSummary();
            RowCount = Calendar.Weeks.Count;
            Cells = MakeCells();
        }
    }

    private string MakeMonthTitle() => Texts.MonthTitle(Calendar.Year, Calendar.Month);

    private string MakeMonthSummary() => Texts.MonthSummary(Calendar.DoneCount, Calendar.LittleCount);

    private List<CalendarCell> MakeCells()
    {
        var cells = new List<CalendarCell>(31);
        var weeks = Calendar.Weeks;
        for (var row = 0; row < weeks.Count; row++)
        {
            var week = weeks[row];
            for (var column = 0; column < week.Count; column++)
            {
                if (week[column] is not { } day)
                {
                    continue;
                }
                cells.Add(new CalendarCell(
                    day,
                    row,
                    column,
                    day.Day.ToString(CultureInfo.InvariantCulture),
                    Texts.DayDescription(day.DateOnly, day.Status, day.IsToday)));
            }
        }
        return cells;
    }
}
