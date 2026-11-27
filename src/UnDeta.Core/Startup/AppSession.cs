using UnDeta.Core.Backup;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Startup;

/// <summary>
/// 起動の組み立て（SPEC「品質」: 起動が速いこと、DB の初期化はバックグラウンドで）。
/// <list type="bullet">
/// <item>コンストラクタでは DB に触れず、画面どうしの同期（ホーム・カレンダー・ヒートマップ・バックアップ）だけをつなぐ。</item>
/// <item><see cref="StartAsync"/> でバックグラウンドで DB を初期化し、前回残ったバックアップの一時ファイルを消してから、各画面を読み込む。</item>
/// <item>初期化の失敗は例外にせず <see cref="State"/> に残し、各画面は保存の失敗（HasStorageError）を表示する。壊れた DB を作り直さない。</item>
/// </list>
/// </summary>
public sealed class AppSession : IDisposable
{
    private readonly RecordRepository _repository;
    private readonly string _cacheDirectory;
    private readonly HomeViewModel _home;
    private readonly CalendarViewModel _calendar;
    private readonly HeatmapViewModel _heatmap;
    private readonly BackupViewModel _backup;
    private readonly List<IDisposable> _subscriptions;
    private readonly object _gate = new();
    private Task? _start;
    private volatile StartupState _state = StartupState.NotStarted;
    private bool _disposed;

    public AppSession(
        RecordRepository repository,
        string cacheDirectory,
        HomeViewModel home,
        CalendarViewModel calendar,
        HeatmapViewModel heatmap,
        BackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrEmpty(cacheDirectory);
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(heatmap);
        ArgumentNullException.ThrowIfNull(backup);

        _repository = repository;
        _cacheDirectory = cacheDirectory;
        _home = home;
        _calendar = calendar;
        _heatmap = heatmap;
        _backup = backup;

        _subscriptions =
        [
            calendar.SyncWith(home),
            heatmap.SyncWith(home),
            heatmap.SyncWith(calendar),
            home.SyncWith(backup),
            calendar.SyncWith(backup),
            heatmap.SyncWith(backup),
        ];
    }

    /// <summary>DB の初期化の状態。</summary>
    public StartupState State => _state;

    /// <summary>初期化が終わったか（成否を問わない）。終わるまでは <see cref="RefreshAll"/> は何もしない。</summary>
    public bool IsStarted => _state is StartupState.Ready or StartupState.Failed or StartupState.NewerSchema;

    /// <summary>
    /// DB の初期化（バックグラウンド）→ 一時ファイルの掃除 → 各画面の読み込み。何度呼んでも同じ Task を返す。
    /// 読み込みは呼び出し元の同期コンテキスト（UI スレッド）に戻ってから行う。
    /// </summary>
    public Task StartAsync()
    {
        lock (_gate)
        {
            return _start ??= StartCoreAsync();
        }
    }

    private async Task StartCoreAsync()
    {
        _state = StartupState.Starting;
        _state = await Task.Run(InitializeStorage);
        RefreshAll();
    }

    private StartupState InitializeStorage()
    {
        var state = InitializeDatabase();
        try
        {
            BackupExporter.DeleteTemporaryFiles(_cacheDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 掃除できなくても起動は続ける（次回また消す）
        }

        return state;
    }

    private StartupState InitializeDatabase()
    {
        try
        {
            _repository.Initialize();
            return StartupState.Ready;
        }
        catch (UnsupportedSchemaVersionException)
        {
            return StartupState.NewerSchema;
        }
        catch (Exception ex) when (StorageFailures.IsStorageFailure(ex))
        {
            return StartupState.Failed;
        }
    }

    /// <summary>
    /// 各画面を読み直す（画面の表示時・復帰時など）。初期化が終わる前は、未初期化の DB を読みにいかず false を返す。
    /// </summary>
    public bool RefreshAll()
    {
        if (!IsStarted)
        {
            return false;
        }

        _home.Refresh();
        _calendar.Refresh();
        _heatmap.Refresh();
        _backup.Refresh();
        return true;
    }

    /// <summary>
    /// 復帰時（Resume）: 各画面を今日の日付で読み直す。初期化前は false。
    /// 日付が変わっていれば <see cref="RefreshIfDateChanged"/> と同じく、今月を表示していたカレンダーは新しい今月に移る。
    /// 同じ日でも、記録やバックアップの状態を読み直す。
    /// </summary>
    public bool Resume() => RefreshIfDateChanged() || RefreshAll();

    /// <summary>
    /// アプリを開いたまま日付が変わっていれば、日付に関わる画面（ホーム・カレンダー・ヒートマップ・バックアップの催促）を
    /// 読み直して true。同じ日なら DB に触れずに false。初期化前も false。
    /// </summary>
    public bool RefreshIfDateChanged()
    {
        if (!IsStarted)
        {
            return false;
        }

        // 短絡させずに全画面を確認する
        var changed = _home.RefreshIfDateChanged();
        changed |= _calendar.RefreshIfDateChanged();
        changed |= _heatmap.RefreshIfDateChanged();
        if (changed)
        {
            _backup.Refresh();
        }

        return changed;
    }

    /// <summary>次に <see cref="RefreshIfDateChanged"/> で確認するまでの時間（画面側のタイマーに使う）。</summary>
    public TimeSpan NextDateCheckDelay => DateChangeSchedule.NextCheckDelay(_home.TimeUntilNextDay);

    /// <summary>画面どうしの同期を解除する。</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
    }
}
