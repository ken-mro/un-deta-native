using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Records;
using UnDeta.Core.Services;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// ホーム（SPEC「機能」1〜3）。今日の記録（出た／ちょっと出た）、取り消し、状態表示、
/// 「前回の『出た』から N日」、押下時の演出の種類、日付が変わったときの更新。
/// 表示文字列は持たない（書式・resx は画面側のタスクで）。
/// 保存の失敗は例外にせず <see cref="HasStorageError"/> で伝える（記録データはログ・例外に出さない）。
/// </summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly RecordRepository _repository;
    private readonly IClock _clock;
    private readonly IMotionPreferences _motion;

    public HomeViewModel(RecordRepository repository, IClock clock, IMotionPreferences motion)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(motion);

        _repository = repository;
        _clock = clock;
        _motion = motion;
        Today = clock.Today;
    }

    /// <summary>押したときの演出。状態を更新した後に発生する。</summary>
    public event EventHandler<Celebration>? Celebrated;

    /// <summary>ホームで記録を変えたとき（記録・取り消し）。カレンダーなどの表示の同期に使う。</summary>
    public event EventHandler? RecordsChanged;

    /// <summary>表示中の「今日」（ローカル日付）。</summary>
    [ObservableProperty]
    public partial DateOnly Today { get; private set; }

    /// <summary>今日の記録。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRecorded), nameof(IsDone), nameof(IsLittle))]
    [NotifyCanExecuteChangedFor(nameof(UndoTodayCommand))]
    public partial RecordStatus TodayStatus { get; private set; }

    /// <summary>前回の「出た」（「ちょっと出た」を含む）からの日数。今日記録済み・記録なしなら null（表示しない）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDaysSinceLast))]
    public partial int? DaysSinceLast { get; private set; }

    /// <summary>直近の読み込み・保存に失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    public bool IsRecorded => RecordStatuses.IsRecorded(TodayStatus);

    public bool IsDone => TodayStatus == RecordStatus.Done;

    public bool IsLittle => TodayStatus == RecordStatus.Little;

    public bool HasDaysSinceLast => DaysSinceLast is not null;

    /// <summary>次のローカル日付の 0 時までの時間（常に正）。画面側で日付の変化を待つタイマーに使う。</summary>
    public TimeSpan TimeUntilNextDay
    {
        get
        {
            var now = _clock.Now;
            var midnight = DateOnly.FromDateTime(now.DateTime).AddDays(1).ToDateTime(TimeOnly.MinValue);
            var remaining = midnight - now.DateTime;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.FromTicks(1);
        }
    }

    /// <summary>今日の日付と記録を読み直す（表示時・復帰時・ほかの画面での変更後）。</summary>
    public void Refresh() => TryStorage(() => Load(_clock.Today));

    /// <summary>
    /// バックアップの復元で記録が変わったら読み直す（演出はしない）。返り値を Dispose すると同期をやめる。
    /// </summary>
    public IDisposable SyncWith(BackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(backup);

        EventHandler handler = (_, _) => Refresh();
        backup.RecordsChanged += handler;
        return new EventSubscription(() => backup.RecordsChanged -= handler);
    }

    /// <summary>日付が変わっていれば読み直して true。同じ日なら何もしない。</summary>
    public bool RefreshIfDateChanged()
    {
        if (_clock.Today == Today)
        {
            return false;
        }
        Refresh();
        return true;
    }

    [RelayCommand]
    private void RecordDone() => Record(RecordStatus.Done, CelebrationKind.Done);

    [RelayCommand]
    private void RecordLittle() => Record(RecordStatus.Little, CelebrationKind.Little);

    [RelayCommand(CanExecute = nameof(IsRecorded))]
    private void UndoToday()
    {
        var today = _clock.Today;
        if (today != Today)
        {
            // 表示していた日と違う日を消さない。表示を新しい日にするだけ
            Refresh();
            return;
        }

        var deleted = false;
        if (TryStorage(() =>
        {
            deleted = _repository.Delete(today);
            Load(today);
        }) && deleted)
        {
            RecordsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Record(RecordStatus status, CelebrationKind kind)
    {
        // 押した時点の「今日」に記録する（表示が前日のままでも）
        var today = _clock.Today;
        if (!TryStorage(() =>
        {
            _repository.Set(today, status);
            Load(today);
        }))
        {
            return;
        }

        RecordsChanged?.Invoke(this, EventArgs.Empty);
        var style = _motion.IsReduceMotionEnabled ? CelebrationStyle.Reduced : CelebrationStyle.Normal;
        Celebrated?.Invoke(this, new Celebration(kind, style));
    }

    private void Load(DateOnly today)
    {
        var records = _repository.GetAll();
        var status = records.TryGetValue(DateKey.ToKey(today), out var s) ? s : RecordStatus.None;
        var days = SinceLastDone.ForDisplay(records, today);

        Today = today;
        TodayStatus = status;
        DaysSinceLast = days;
    }

    /// <summary>保存・読み込みを行い、成功したら true。失敗しても表示中の値は変えない。</summary>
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
