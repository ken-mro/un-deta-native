using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Calendar;
using UnDeta.Core.Records;
using UnDeta.Core.Services;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 月のカレンダー（SPEC「機能」4）。前後の月への移動（今月より先には進めない）、
/// 日付をタップしたときの記録シート（<see cref="DayRecordSheetViewModel"/>: ホームと同じキャラクターボタンと演出、記録を消す／キャンセル、
/// 未来の日は押せない、閉じた後にそのマスが弾む <see cref="DayBumped"/>）、ホームとの同期（<see cref="SyncWith"/>）。
/// 「まとめて記録」（<see cref="IsBulkMode"/>）: シートを出さずに選んだ種類で直接記録・解除する（タップ <see cref="TapInBulk"/>、
/// なぞる <see cref="BeginBulkStroke"/>〜<see cref="EndBulkStroke"/>。なぞり始めのマスで記録か解除かを決める）。
/// 表示文字列は持たない（シートの文言は <see cref="CalendarEditTexts"/> で受け取る）。
/// 保存の失敗は例外にせず <see cref="HasStorageError"/> で伝える（記録データはログ・例外に出さない）。
/// </summary>
public sealed partial class CalendarViewModel : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, RecordStatus> NoRecords = new Dictionary<string, RecordStatus>();

    private readonly RecordRepository _repository;
    private readonly IClock _clock;
    private readonly IDaySheetService _sheets;
    private readonly IMotionPreferences _motion;
    private readonly CalendarEditTexts _texts;

    public CalendarViewModel(
        RecordRepository repository, IClock clock, IDaySheetService sheets, IMotionPreferences motion, CalendarEditTexts texts)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(motion);
        ArgumentNullException.ThrowIfNull(texts);

        _repository = repository;
        _clock = clock;
        _sheets = sheets;
        _motion = motion;
        _texts = texts;

        // DB には触れない（読み込みは Refresh で）。それまでは今月を記録なしで表示する
        var today = clock.Today;
        Today = today;
        Calendar = MonthCalendar.ForToday(NoRecords, today);
    }

    /// <summary>カレンダーで記録を変えたとき（修正・削除）。ホームなどの表示の同期に使う。</summary>
    public event EventHandler? RecordsChanged;

    /// <summary>
    /// そのマスを少し弾ませる: 記録シートで「出た」「ちょっと出た」を記録し、シートが閉じた後。
    /// 「まとめて記録」では記録・解除でマスが変わるたび（大きな演出はしない）。保存に失敗したときは発生しない。
    /// </summary>
    public event EventHandler<DateOnly>? DayBumped;

    /// <summary>なぞっている最中の決定（null は、まだ決まっていない＝過去の日に触れていない）。</summary>
    private BulkStrokeAction? _strokeAction;

    /// <summary>なぞっている最中に通ったマス（同じなぞりの中で2度変えない）。</summary>
    private readonly HashSet<DateOnly> _strokeVisited = [];

    /// <summary>なぞっている最中に、1つでもマスを変えたか。</summary>
    private bool _strokeChanged;

    /// <summary>なぞっている間に記録が変わったが、まだ <see cref="RecordsChanged"/> を知らせていない（指を離したときに知らせる）。</summary>
    private bool _recordsChangedHeld;

    /// <summary>「まとめて記録」中か。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBulkMode))]
    [NotifyCanExecuteChangedFor(nameof(StartBulkCommand), nameof(FinishBulkCommand))]
    public partial bool IsBulkMode { get; private set; }

    /// <summary>「まとめて記録」で選んでいる種類（「出た」または「ちょっと出た」）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBulkDone), nameof(IsBulkLittle))]
    public partial RecordStatus BulkStatus { get; private set; } = RecordStatus.Done;

    /// <summary>「まとめて記録」中でない（入るボタンを出す）。</summary>
    public bool IsNotBulkMode => !IsBulkMode;

    /// <summary>「出た」を選んでいる。</summary>
    public bool IsBulkDone => BulkStatus == RecordStatus.Done;

    /// <summary>「ちょっと出た」を選んでいる。</summary>
    public bool IsBulkLittle => BulkStatus == RecordStatus.Little;

    /// <summary>なぞっている最中か。</summary>
    public bool IsBulkStrokeActive { get; private set; }

    /// <summary>表示中の「今日」（ローカル日付）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurrentMonth))]
    [NotifyCanExecuteChangedFor(nameof(ShowCurrentMonthCommand))]
    public partial DateOnly Today { get; private set; }

    /// <summary>表示中の月のカレンダー。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Year), nameof(Month), nameof(MonthKey), nameof(Weeks),
        nameof(DoneCount), nameof(LittleCount), nameof(IsCurrentMonth))]
    [NotifyCanExecuteChangedFor(nameof(PreviousMonthCommand), nameof(NextMonthCommand), nameof(ShowCurrentMonthCommand))]
    public partial MonthCalendar Calendar { get; private set; }

    /// <summary>直近の読み込み・保存に失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    public int Year => Calendar.Year;

    public int Month => Calendar.Month;

    /// <summary>表示中の月キー（YYYY-MM）。</summary>
    public string MonthKey => Calendar.MonthKey;

    /// <summary>日曜始まりの週の行（その月以外のマスは null）。</summary>
    public IReadOnlyList<IReadOnlyList<CalendarDay?>> Weeks => Calendar.Weeks;

    /// <summary>その月の今日までの「出た」の日数。</summary>
    public int DoneCount => Calendar.DoneCount;

    /// <summary>その月の今日までの「ちょっと出た」の日数。</summary>
    public int LittleCount => Calendar.LittleCount;

    /// <summary>今月を表示しているか。</summary>
    public bool IsCurrentMonth => Calendar.Year == Today.Year && Calendar.Month == Today.Month;

    /// <summary>
    /// 表示中の月の記録と今日の日付を読み直す（表示時・復帰時・ほかの画面での変更後）。
    /// 表示中の月が今月より先になっていれば（時計を戻した場合）今月にする。
    /// </summary>
    public void Refresh() => TryStorage(() => Load(Calendar.Year, Calendar.Month, _clock.Today));

    /// <summary>
    /// 日付が変わっていれば読み直して true。今月を表示していた場合は新しい今月に移る。同じ日なら何もしない。
    /// </summary>
    public bool RefreshIfDateChanged()
    {
        var today = _clock.Today;
        if (today == Today)
        {
            return false;
        }

        var (year, month) = IsCurrentMonth ? (today.Year, today.Month) : (Calendar.Year, Calendar.Month);
        TryStorage(() => Load(year, month, today));
        return true;
    }

    /// <summary>
    /// その日の記録を「出た」または「ちょっと出た」にする。変えたら true。
    /// 未来の日・同じ状態・保存の失敗は false。「出た」「ちょっと出た」以外は <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public bool SetStatus(DateOnly date, RecordStatus status)
    {
        if (!RecordStatuses.IsRecorded(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "「出た」「ちょっと出た」以外は設定できません。");
        }

        return Change(date, () =>
        {
            if (_repository.Get(date) == status)
            {
                return false;
            }
            _repository.Set(date, status);
            return true;
        });
    }

    /// <summary>その日の記録を消す。消したら true。未来の日・記録なし・保存の失敗は false。</summary>
    public bool ClearRecord(DateOnly date) => Change(date, () => _repository.Delete(date));

    /// <summary>
    /// ホームと同期する: ホームで記録を変えたらカレンダーを読み直し、カレンダーで変えたらホームを読み直す。
    /// 返り値を Dispose すると同期をやめる。
    /// </summary>
    public IDisposable SyncWith(HomeViewModel home)
    {
        ArgumentNullException.ThrowIfNull(home);

        EventHandler onHomeChanged = (_, _) => Refresh();
        EventHandler onCalendarChanged = (_, _) => home.Refresh();
        home.RecordsChanged += onHomeChanged;
        RecordsChanged += onCalendarChanged;
        return new EventSubscription(() =>
        {
            home.RecordsChanged -= onHomeChanged;
            RecordsChanged -= onCalendarChanged;
        });
    }

    /// <summary>バックアップの復元で記録が変わったら読み直す。返り値を Dispose すると同期をやめる。</summary>
    public IDisposable SyncWith(BackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(backup);

        EventHandler handler = (_, _) => Refresh();
        backup.RecordsChanged += handler;
        return new EventSubscription(() => backup.RecordsChanged -= handler);
    }

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void PreviousMonth()
    {
        if (!Calendar.CanGoPrev)
        {
            return;
        }
        var target = AddMonths(Calendar.Year, Calendar.Month, -1);
        TryStorage(() => Load(target.Year, target.Month, _clock.Today));
    }

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextMonth()
    {
        if (!Calendar.CanGoNext)
        {
            return;
        }
        // Load が今月より先にならないよう抑える（押した時点の今日で判定）
        var target = AddMonths(Calendar.Year, Calendar.Month, 1);
        TryStorage(() => Load(target.Year, target.Month, _clock.Today));
    }

    [RelayCommand(CanExecute = nameof(CanShowCurrentMonth))]
    private void ShowCurrentMonth()
    {
        var today = _clock.Today;
        TryStorage(() => Load(today.Year, today.Month, today));
    }

    /// <summary>「まとめて記録」に入る（種類は「出た」から）。</summary>
    [RelayCommand(CanExecute = nameof(IsNotBulkMode))]
    private void StartBulk()
    {
        BulkStatus = RecordStatus.Done;
        IsBulkMode = true;
    }

    /// <summary>「まとめて記録」を終える（なぞっている最中ならそこで終える）。</summary>
    [RelayCommand(CanExecute = nameof(IsBulkMode))]
    private void FinishBulk()
    {
        EndBulkStroke();
        IsBulkMode = false;
    }

    [RelayCommand]
    private void ChooseBulkDone() => BulkStatus = RecordStatus.Done;

    [RelayCommand]
    private void ChooseBulkLittle() => BulkStatus = RecordStatus.Little;

    /// <summary>
    /// 「まとめて記録」でマスをタップした（読み上げのダブルタップも同じ）: 選んだ種類で記録済みなら未記録に戻し、
    /// それ以外は選んだ種類で記録する。変えたら true（マスが弾む）。モード外・未来の日・保存の失敗は false。
    /// </summary>
    public bool TapInBulk(DateOnly date)
    {
        if (!IsBulkMode || IsBulkStrokeActive)
        {
            return false;
        }

        BeginBulkStroke(date);
        var changed = _strokeChanged;
        EndBulkStroke();
        return changed;
    }

    /// <summary>
    /// 「まとめて記録」でなぞり始めた。最初に触れた過去の日で、記録か解除かを決める
    /// （選んだ種類で記録済みなら、なぞった日をすべて未記録に戻す。それ以外は、なぞった日をすべて選んだ種類で記録する）。
    /// </summary>
    public void BeginBulkStroke(DateOnly date)
    {
        if (!IsBulkMode)
        {
            return;
        }

        _strokeAction = null;
        _strokeVisited.Clear();
        _strokeChanged = false;
        IsBulkStrokeActive = true;
        ContinueBulkStroke(date);
    }

    /// <summary>なぞってそのマスに入った。未来の日・同じなぞりで通ったマスは何もしない。</summary>
    public void ContinueBulkStroke(DateOnly date)
    {
        if (!IsBulkMode || !IsBulkStrokeActive || date > _clock.Today || !_strokeVisited.Add(date))
        {
            return;
        }

        if (_strokeAction is null)
        {
            RecordStatus first = RecordStatus.None;
            if (!TryStorage(() => first = _repository.Get(date)))
            {
                _strokeVisited.Remove(date);
                return;
            }
            _strokeAction = first == BulkStatus ? BulkStrokeAction.Clear : BulkStrokeAction.Record;
        }

        var changed = _strokeAction == BulkStrokeAction.Clear ? ClearRecord(date) : SetStatus(date, BulkStatus);
        if (changed)
        {
            _strokeChanged = true;
            DayBumped?.Invoke(this, date);
        }
    }

    /// <summary>
    /// なぞり終えた（指を離した・取り消された）。なぞっている間に記録が変わっていたら、ここで1回だけ <see cref="RecordsChanged"/> を知らせる
    /// （なぞっている間にホームの表示が変わると、1列の画面ではカレンダーが上下にずれて指が別の行に当たるため）。
    /// </summary>
    public void EndBulkStroke()
    {
        IsBulkStrokeActive = false;
        _strokeAction = null;
        _strokeVisited.Clear();
        if (_recordsChangedHeld)
        {
            _recordsChangedHeld = false;
            RecordsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 日付をタップしたときの記録シート。選んだらすぐ保存し（シートが演出している間に後ろのカレンダーが変わる）、
    /// シートが閉じてから、記録できたマスを弾ませる（<see cref="DayBumped"/>）。未来の日・空きマスでは何もしない。
    /// 実行中（シートを出している間）は次のシートを出さない。
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanEditDay))]
    private async Task EditDayAsync(CalendarDay? day)
    {
        if (day is null || day.DateOnly > _clock.Today)
        {
            return;
        }

        if (IsBulkMode)
        {
            // まとめて記録中はシートを出さず、選んだ種類で直接記録・解除する
            TapInBulk(day.DateOnly);
            return;
        }

        var date = day.DateOnly;
        var sheet = new DayRecordSheetViewModel(date, day.Status, _texts, _motion);
        var closed = _sheets.ShowAsync(sheet);

        // 何も選ばずに閉じた（サービスがキャンセルを伝えなかった）場合もキャンセルとして扱い、待ち続けない
        if (await Task.WhenAny(sheet.Result, closed) == closed)
        {
            sheet.Cancel();
        }

        var bump = false;
        switch (await sheet.Result)
        {
            case DaySheetChoice.Done:
                bump = Record(date, RecordStatus.Done);
                break;
            case DaySheetChoice.Little:
                bump = Record(date, RecordStatus.Little);
                break;
            case DaySheetChoice.Clear:
                ClearRecord(date);
                break;
            default:
                break; // キャンセル
        }

        await closed;
        if (bump)
        {
            DayBumped?.Invoke(this, date);
        }
    }

    /// <summary>シートでの記録。同じ状態を選び直した場合も、保存に失敗していなければ記録できたとみなす。</summary>
    private bool Record(DateOnly date, RecordStatus status) =>
        SetStatus(date, status) || (!HasStorageError && date <= _clock.Today);

    private bool CanGoPrevious() => Calendar.CanGoPrev;

    private bool CanGoNext() => Calendar.CanGoNext;

    private bool CanShowCurrentMonth() => !IsCurrentMonth;

    private static bool CanEditDay(CalendarDay? day) => day is { IsFuture: false };

    /// <summary>記録を変える操作。未来の日は触らない。変わったら読み直して <see cref="RecordsChanged"/> を発生させる。</summary>
    private bool Change(DateOnly date, Func<bool> apply)
    {
        var today = _clock.Today;
        if (date > today)
        {
            return false;
        }

        var changed = false;
        if (!TryStorage(() =>
        {
            changed = apply();
            Load(Calendar.Year, Calendar.Month, today);
        }) || !changed)
        {
            return false;
        }

        if (IsBulkStrokeActive)
        {
            _recordsChangedHeld = true;
        }
        else
        {
            RecordsChanged?.Invoke(this, EventArgs.Empty);
        }
        return true;
    }

    /// <summary>指定の月（今月より先なら今月）を読み込んで表示する。失敗したら表示中の値は変えない。</summary>
    private void Load(int year, int month, DateOnly today)
    {
        if ((year, month).CompareTo((today.Year, today.Month)) > 0)
        {
            (year, month) = (today.Year, today.Month);
        }

        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var records = _repository.GetRange(first, last);
        var calendar = MonthCalendar.Build(records, year, month, today);

        Today = today;
        Calendar = calendar;
    }

    private enum BulkStrokeAction
    {
        Record,
        Clear,
    }

    private static (int Year, int Month) AddMonths(int year, int month, int delta)
    {
        // 0001-01 より前・9999-12 より後へは呼び出し側（CanGoPrev／今月で抑える）で行かない
        var first = new DateOnly(year, month, 1).AddMonths(delta);
        return (first.Year, first.Month);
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
