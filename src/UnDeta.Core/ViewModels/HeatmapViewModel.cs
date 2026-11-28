using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Heatmap;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 1年（1月〜12月）ごとのヒートマップ（SPEC「機能」5）。表示中の年を日曜始まりの週の列で表示する。
/// 最初は今年。‹ ›（<see cref="PreviousYearCommand"/>・<see cref="NextYearCommand"/>）で年を切り替える:
/// 戻れるのはいちばん古い記録がある年（<see cref="MinYear"/>、記録がなければ今年）まで、今年より先へは進めない。
/// <b>見るだけ</b>（マスの操作はない）。読み上げ用に、表示中の年と、その年の「出た」「ちょっと出た」の日数のまとめ
/// （<see cref="AccessibleSummary"/>、文言は <see cref="HeatmapTexts"/> で受け取る）を持つ。
/// ホーム・カレンダー・復元で記録が変わったら読み直す（<see cref="SyncWith(HomeViewModel)"/> など）。読み直しても選んだ年は保ち、
/// 戻れる範囲から外れたら（復元で古い年がなくなった・時計を戻した）範囲に詰める。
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

        // DB には触れない（読み込みは Refresh で）。それまでは記録なしの今年を表示する
        var today = clock.Today;
        Today = today;
        MinYear = today.Year;
        Heatmap = YearHeatmap.Build(NoRecords, today.Year, today);
    }

    /// <summary>表示中の「今日」（ローカル日付）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurrentYear), nameof(CanGoNext))]
    [NotifyCanExecuteChangedFor(nameof(NextYearCommand))]
    public partial DateOnly Today { get; private set; }

    /// <summary>戻れるいちばん前の年（いちばん古い記録がある年。記録がなければ今年。今年より後にはしない）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoPrevious))]
    [NotifyCanExecuteChangedFor(nameof(PreviousYearCommand))]
    public partial int MinYear { get; private set; }

    /// <summary>表示中のヒートマップ。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Year), nameof(IsCurrentYear), nameof(CanGoPrevious), nameof(CanGoNext),
        nameof(Weeks), nameof(MonthLabels), nameof(StartDate), nameof(EndDate),
        nameof(DoneCount), nameof(LittleCount), nameof(RecordedCount), nameof(AccessibleSummary))]
    [NotifyCanExecuteChangedFor(nameof(PreviousYearCommand), nameof(NextYearCommand))]
    public partial YearHeatmap Heatmap { get; private set; }

    /// <summary>表示中の年。</summary>
    public int Year => Heatmap.Year;

    /// <summary>今年を表示しているか。</summary>
    public bool IsCurrentYear => Heatmap.Year == Today.Year;

    /// <summary>前の年へ戻れるか（いちばん古い記録がある年より前へは戻れない）。</summary>
    public bool CanGoPrevious => Heatmap.Year > MinYear;

    /// <summary>次の年へ進めるか（今年より先へは進めない）。</summary>
    public bool CanGoNext => Heatmap.Year < Today.Year;

    /// <summary>直近の読み込みに失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    /// <summary>週の列。各列は日曜〜土曜の7マスで、範囲外のマスは null。</summary>
    public IReadOnlyList<IReadOnlyList<HeatmapDay?>> Weeks => Heatmap.Weeks;

    /// <summary>列ごとの月の見出し（月の番号 1〜12 か null）。表示は言語別に書式化する。</summary>
    public IReadOnlyList<int?> MonthLabels => Heatmap.MonthLabels;

    /// <summary>範囲の最初の日（表示中の年の 1月1日）。</summary>
    public DateOnly StartDate => Heatmap.StartDate;

    /// <summary>範囲の最後の日（表示中の年の 12月31日）。</summary>
    public DateOnly EndDate => Heatmap.EndDate;

    /// <summary>表示中の年の今日までの「出た」の日数。</summary>
    public int DoneCount => Heatmap.DoneCount;

    /// <summary>表示中の年の今日までの「ちょっと出た」の日数。</summary>
    public int LittleCount => Heatmap.LittleCount;

    /// <summary>表示中の年の今日までの記録のある日数。</summary>
    public int RecordedCount => Heatmap.RecordedCount;

    /// <summary>読み上げ用のまとめ（例:「2026年に『出た』日: N日（ちょっと M日）」）。個々の日付は含めない。</summary>
    public string AccessibleSummary => _texts.Summary(Heatmap.Year, Heatmap.DoneCount, Heatmap.LittleCount);

    /// <summary>
    /// 今日の日付と表示中の年の記録を読み直す（表示時・復帰時・ほかの画面での変更後）。選んだ年は保つ
    /// （戻れる範囲から外れていれば範囲に詰める）。
    /// </summary>
    public void Refresh() => TryStorage(() => Load(Heatmap.Year, _clock.Today));

    /// <summary>
    /// 日付が変わっていれば読み直して true。今年を表示していて年が変わったら新しい今年に移る。同じ日なら何もしない。
    /// </summary>
    public bool RefreshIfDateChanged()
    {
        var today = _clock.Today;
        if (today == Today)
        {
            return false;
        }

        var year = IsCurrentYear ? today.Year : Heatmap.Year;
        TryStorage(() => Load(year, today));
        return true;
    }

    /// <summary>前の年へ（‹）。</summary>
    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void PreviousYear()
    {
        if (CanGoPrevious)
        {
            TryStorage(() => Load(Heatmap.Year - 1, _clock.Today));
        }
    }

    /// <summary>次の年へ（›）。今年より先へは進めない。</summary>
    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextYear()
    {
        if (CanGoNext)
        {
            TryStorage(() => Load(Heatmap.Year + 1, _clock.Today));
        }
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

    /// <summary>
    /// その年（戻れる範囲に詰める）を読み込んで表示する。戻れる範囲は、いちばん古い記録がある年〜今年。
    /// 失敗したら表示中の値は変えない。
    /// </summary>
    private void Load(int year, DateOnly today)
    {
        var oldest = _repository.GetOldestDate();
        var minYear = Math.Min(oldest?.Year ?? today.Year, today.Year);
        year = Math.Clamp(year, minYear, today.Year);
        var records = _repository.GetRange(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var heatmap = YearHeatmap.Build(records, year, today);

        Today = today;
        MinYear = minYear;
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
