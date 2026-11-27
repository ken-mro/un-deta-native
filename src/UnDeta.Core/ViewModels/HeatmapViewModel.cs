using CommunityToolkit.Mvvm.ComponentModel;
using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 直近1年のヒートマップ（SPEC「機能」5）。今日を含む直近 365 日を日曜始まりの週の列で表示する。
/// <b>見るだけ</b>（コマンドを持たない）。読み上げ用に、範囲内の「出た」「ちょっと出た」の日数のまとめ
/// （<see cref="AccessibleSummary"/>、文言は <see cref="HeatmapTexts"/> で受け取る）を持つ。
/// ホーム・カレンダーで記録が変わったら読み直す（<see cref="SyncWith(HomeViewModel)"/>）。
/// 保存の失敗は例外にせず <see cref="HasStorageError"/> で伝える（記録データはログ・例外に出さない）。
/// </summary>
public sealed partial class HeatmapViewModel : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, RecordStatus> NoRecords = new Dictionary<string, RecordStatus>();

    private readonly RecordRepository _repository;
    private readonly IClock _clock;
    private readonly HeatmapTexts _texts;

    public HeatmapViewModel(RecordRepository repository, IClock clock, HeatmapTexts texts)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(texts);

        _repository = repository;
        _clock = clock;
        _texts = texts;

        // DB には触れない（読み込みは Refresh で）。それまでは記録なしの1年を表示する
        var today = clock.Today;
        Today = today;
        Heatmap = YearHeatmap.Build(NoRecords, today);
    }

    /// <summary>表示中の「今日」（ローカル日付）。</summary>
    [ObservableProperty]
    public partial DateOnly Today { get; private set; }

    /// <summary>表示中のヒートマップ。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Weeks), nameof(MonthLabels), nameof(StartDate), nameof(EndDate),
        nameof(DoneCount), nameof(LittleCount), nameof(RecordedCount), nameof(AccessibleSummary))]
    public partial YearHeatmap Heatmap { get; private set; }

    /// <summary>直近の読み込みに失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    /// <summary>週の列。各列は日曜〜土曜の7マスで、範囲外のマスは null。</summary>
    public IReadOnlyList<IReadOnlyList<HeatmapDay?>> Weeks => Heatmap.Weeks;

    /// <summary>列ごとの月の見出し（月の番号 1〜12 か null）。表示は言語別に書式化する。</summary>
    public IReadOnlyList<int?> MonthLabels => Heatmap.MonthLabels;

    /// <summary>範囲の最初の日（今日の 364 日前）。</summary>
    public DateOnly StartDate => Heatmap.StartDate;

    /// <summary>範囲の最後の日（今日）。</summary>
    public DateOnly EndDate => Heatmap.EndDate;

    /// <summary>直近1年の「出た」の日数。</summary>
    public int DoneCount => Heatmap.DoneCount;

    /// <summary>直近1年の「ちょっと出た」の日数。</summary>
    public int LittleCount => Heatmap.LittleCount;

    /// <summary>直近1年の記録のある日数。</summary>
    public int RecordedCount => Heatmap.RecordedCount;

    /// <summary>読み上げ用のまとめ（例:「直近1年で『出た』日: N日（ちょっと M日）」）。個々の日付は含めない。</summary>
    public string AccessibleSummary => _texts.Summary(Heatmap.DoneCount, Heatmap.LittleCount);

    /// <summary>今日の日付と直近1年の記録を読み直す（表示時・復帰時・ほかの画面での変更後）。</summary>
    public void Refresh() => TryStorage(() => Load(_clock.Today));

    /// <summary>日付が変わっていれば読み直して true（範囲を1日ずらす）。同じ日なら何もしない。</summary>
    public bool RefreshIfDateChanged()
    {
        var today = _clock.Today;
        if (today == Today)
        {
            return false;
        }

        TryStorage(() => Load(today));
        return true;
    }

    /// <summary>ホームで記録が変わったら読み直す。返り値を Dispose すると同期をやめる。</summary>
    public IDisposable SyncWith(HomeViewModel home)
    {
        ArgumentNullException.ThrowIfNull(home);

        EventHandler handler = (_, _) => Refresh();
        home.RecordsChanged += handler;
        return new EventSubscription(() => home.RecordsChanged -= handler);
    }

    /// <summary>カレンダーで記録が変わったら読み直す。返り値を Dispose すると同期をやめる。</summary>
    public IDisposable SyncWith(CalendarViewModel calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        EventHandler handler = (_, _) => Refresh();
        calendar.RecordsChanged += handler;
        return new EventSubscription(() => calendar.RecordsChanged -= handler);
    }

    /// <summary>バックアップの復元で記録が変わったら読み直す。返り値を Dispose すると同期をやめる。</summary>
    public IDisposable SyncWith(BackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(backup);

        EventHandler handler = (_, _) => Refresh();
        backup.RecordsChanged += handler;
        return new EventSubscription(() => backup.RecordsChanged -= handler);
    }

    /// <summary>今日までの直近1年を読み込んで表示する。失敗したら表示中の値は変えない。</summary>
    private void Load(DateOnly today)
    {
        var start = today.AddDays(-(YearHeatmap.DayCount - 1));
        var records = _repository.GetRange(start, today);
        var heatmap = YearHeatmap.Build(records, today);

        Today = today;
        Heatmap = heatmap;
    }

    /// <summary>読み込みを行い、成功したら true。失敗しても表示中の値は変えない。</summary>
    private bool TryStorage(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (StorageFailures.IsStorageFailure(ex))
        {
            HasStorageError = true;
            return false;
        }
        HasStorageError = false;
        return true;
    }
}
