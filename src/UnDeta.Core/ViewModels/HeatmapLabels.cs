using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;
using UnDeta.Core.Theme;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// ヒートマップの欄に出す文字とマス（月の見出し・曜日・365 マスの位置と状態・凡例・読み上げのまとめ）。
/// <see cref="HeatmapViewModel"/> の状態から作り、表示中のヒートマップが変わったら作り直して通知する。
/// 画面はこれを BindingContext にし、固定の文言は <see cref="Texts"/> を使う。<b>見るだけ</b>なのでコマンドは持たない。
/// </summary>
public sealed class HeatmapLabels : ObservableObject, IDisposable
{
    private IReadOnlyList<HeatmapCell> _cells;
    private IReadOnlyList<HeatmapMonthHeader> _monthHeaders;
    private int _columnCount;
    private double _gridWidth;
    private string _accessibleSummary;
    private bool _disposed;

    public HeatmapLabels(HeatmapViewModel heatmap, HeatmapSectionTexts texts)
    {
        ArgumentNullException.ThrowIfNull(heatmap);
        ArgumentNullException.ThrowIfNull(texts);

        Heatmap = heatmap;
        Texts = texts;
        Legend = Array.AsReadOnly(
        [
            new HeatmapLegendItem(RecordStatus.Done, texts.LegendDone),
            new HeatmapLegendItem(RecordStatus.Little, texts.LegendLittle),
            new HeatmapLegendItem(RecordStatus.None, texts.LegendNone),
        ]);
        _cells = MakeCells();
        _monthHeaders = MakeMonthHeaders();
        _columnCount = heatmap.Weeks.Count;
        _gridWidth = HeatmapCellAppearance.Width(_columnCount);
        _accessibleSummary = heatmap.AccessibleSummary;
        Info = new InfoBubbleViewModel(texts.Hint, texts.InfoButton);
        heatmap.PropertyChanged += OnHeatmapChanged;
    }

    public HeatmapViewModel Heatmap { get; }

    public HeatmapSectionTexts Texts { get; }

    /// <summary>説明（見るだけで、修正はカレンダーから）の ⓘ の吹き出し。</summary>
    public InfoBubbleViewModel Info { get; }

    /// <summary>行の左の曜日の見出し（日曜始まり、出さない行は空文字）。</summary>
    public IReadOnlyList<string> WeekdayLabels => Texts.WeekdayLabels;

    /// <summary>凡例（「出た」「ちょっと出た」「未記録」の順）。</summary>
    public IReadOnlyList<HeatmapLegendItem> Legend { get; }

    /// <summary>範囲内の日のマス（古い順。範囲外の空きマスは含まない）。</summary>
    public IReadOnlyList<HeatmapCell> Cells
    {
        get => _cells;
        private set => SetProperty(ref _cells, value);
    }

    /// <summary>月の見出し（列の順）。</summary>
    public IReadOnlyList<HeatmapMonthHeader> MonthHeaders
    {
        get => _monthHeaders;
        private set => SetProperty(ref _monthHeaders, value);
    }

    /// <summary>週の列の数。</summary>
    public int ColumnCount
    {
        get => _columnCount;
        private set => SetProperty(ref _columnCount, value);
    }

    /// <summary>描画領域の幅。</summary>
    public double GridWidth
    {
        get => _gridWidth;
        private set => SetProperty(ref _gridWidth, value);
    }

    /// <summary>描画領域の高さ。</summary>
    public double GridHeight => HeatmapCellAppearance.Height;

    /// <summary>読み上げ用のまとめ（「直近1年で『出た』日: N日（ちょっと M日）」）。グリッド全体の説明に使う。</summary>
    public string AccessibleSummary
    {
        get => _accessibleSummary;
        private set => SetProperty(ref _accessibleSummary, value);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Heatmap.PropertyChanged -= OnHeatmapChanged;
    }

    private void OnHeatmapChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HeatmapViewModel.Heatmap) or null or "")
        {
            ColumnCount = Heatmap.Weeks.Count;
            GridWidth = HeatmapCellAppearance.Width(ColumnCount);
            MonthHeaders = MakeMonthHeaders();
            Cells = MakeCells();
            AccessibleSummary = Heatmap.AccessibleSummary;
        }
    }

    private List<HeatmapCell> MakeCells()
    {
        var cells = new List<HeatmapCell>(YearHeatmap.DayCount);
        var weeks = Heatmap.Weeks;
        for (var column = 0; column < weeks.Count; column++)
        {
            var week = weeks[column];
            for (var row = 0; row < week.Count; row++)
            {
                if (week[row] is { } day)
                {
                    cells.Add(new HeatmapCell(day.DateOnly, column, row, day.Status, day.IsToday));
                }
            }
        }
        return cells;
    }

    private List<HeatmapMonthHeader> MakeMonthHeaders()
    {
        var headers = new List<HeatmapMonthHeader>(13);
        var labels = Heatmap.MonthLabels;
        for (var column = 0; column < labels.Count; column++)
        {
            if (labels[column] is { } month)
            {
                headers.Add(new HeatmapMonthHeader(column, Texts.MonthLabel(month)));
            }
        }
        return headers;
    }
}
