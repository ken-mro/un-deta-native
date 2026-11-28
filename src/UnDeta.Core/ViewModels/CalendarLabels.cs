using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using UnDeta.Core.Records;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// カレンダー画面に出す文字とマス（月の見出し・その月のまとめ・曜日・マスの位置と読み上げ）。
/// <see cref="CalendarViewModel"/> の状態から作り、表示中のカレンダーが変わったら作り直して通知する。
/// 画面はこれを BindingContext にし、操作は <see cref="Calendar"/> のコマンドを、固定の文言は <see cref="Texts"/> を使う。
/// </summary>
public sealed class CalendarLabels : ObservableObject, IDisposable
{
    private const int DaysPerWeek = 7;

    private string _monthTitle;
    private string _monthSummary;
    private IReadOnlyList<CalendarCell> _cells;
    private int _rowCount;
    private string _bulkDoneHint;
    private string _bulkLittleHint;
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
        _bulkDoneHint = MakeKindHint(RecordStatus.Done);
        _bulkLittleHint = MakeKindHint(RecordStatus.Little);
        BulkInfo = new InfoBubbleViewModel(texts.BulkInstruction, texts.InfoButton) { IsAvailable = calendar.IsBulkMode };
        calendar.PropertyChanged += OnCalendarChanged;
    }

    public CalendarViewModel Calendar { get; }

    public CalendarTexts Texts { get; }

    /// <summary>「まとめて記録」の使い方の ⓘ の吹き出し（モード中だけ ⓘ を出す。モードを抜けたら閉じる）。</summary>
    public InfoBubbleViewModel BulkInfo { get; }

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

    /// <summary>「まとめて記録」の「出た」ボタンの読み上げのヒント（選んでいれば「選択中」、それ以外は空）。</summary>
    public string BulkDoneHint
    {
        get => _bulkDoneHint;
        private set => SetProperty(ref _bulkDoneHint, value);
    }

    /// <summary>「まとめて記録」の「ちょっと出た」ボタンの読み上げのヒント。</summary>
    public string BulkLittleHint
    {
        get => _bulkLittleHint;
        private set => SetProperty(ref _bulkLittleHint, value);
    }

    /// <summary>
    /// マスのグリッド（幅 <paramref name="width"/>・高さ <paramref name="height"/>、すき間なしの7列×<see cref="RowCount"/> 行）の中の
    /// 位置 (<paramref name="x"/>, <paramref name="y"/>) にあるマス。なぞる指の位置からマスを引くのに使う。
    /// グリッドの外・空きマス・まだ大きさが決まっていないときは null。
    /// </summary>
    public CalendarCell? CellAt(double x, double y, double width, double height)
    {
        if (!(width > 0) || !(height > 0) || !(x >= 0) || !(y >= 0) || x >= width || y >= height || RowCount <= 0)
        {
            return null;
        }

        var column = (int)(x / (width / DaysPerWeek));
        var row = (int)(y / (height / RowCount));
        foreach (var cell in Cells)
        {
            if (cell.Row == row && cell.Column == column)
            {
                return cell;
            }
        }
        return null;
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
        else if (e.PropertyName is nameof(CalendarViewModel.IsBulkMode) or nameof(CalendarViewModel.BulkStatus))
        {
            BulkDoneHint = MakeKindHint(RecordStatus.Done);
            BulkLittleHint = MakeKindHint(RecordStatus.Little);
            Cells = MakeCells();
            BulkInfo.IsAvailable = Calendar.IsBulkMode; // モードを抜けると ⓘ を消し、吹き出しも閉じる
        }
    }

    private string MakeKindHint(RecordStatus kind) =>
        Calendar.IsBulkMode && Calendar.BulkStatus == kind ? Texts.BulkSelected : "";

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
                    Texts.DayDescription(day.DateOnly, day.Status, day.IsToday),
                    Calendar.IsBulkMode && !day.IsFuture ? Texts.BulkCellHint(Calendar.BulkStatus, day.Status) : ""));
            }
        }
        return cells;
    }
}
