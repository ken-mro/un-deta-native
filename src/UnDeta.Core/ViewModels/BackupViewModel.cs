using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Backup;
using UnDeta.Core.Services;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// バックアップ画面（SPEC「バックアップ」）。
/// <list type="bullet">
/// <item>書き出し: ZIP を <c>cacheDirectory</c> に作り、共有シートで渡し、終わったら ZIP を消す</item>
/// <item>最後のバックアップ日時（<see cref="MetaKeys.LastBackupAt"/>）の表示と、書き出し成功時の更新。
/// 共有シートで渡せなかったら（例外）元の値に戻す（ファイルを渡せていないのでバックアップしたことにしない）</item>
/// <item>催促（<see cref="BackupReminder"/>）の表示と「あとで」</item>
/// </list>
/// 処理中（<see cref="IsBusy"/>）はコマンドを実行できない。保存の失敗は例外にせず、
/// 読み込みは <see cref="HasStorageError"/>、書き出し・共有はダイアログで伝える（記録データはログ・例外・文言に出さない）。
/// </summary>
public sealed partial class BackupViewModel : ObservableObject
{
    private const string LastBackupAtFormat = "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'";

    private readonly RecordRepository _repository;
    private readonly BackupExporter _exporter;
    private readonly BackupReminder _reminder;
    private readonly IFileShareService _share;
    private readonly IDialogService _dialogs;
    private readonly string _cacheDirectory;
    private readonly BackupTexts _texts;

    /// <param name="repository">記録と meta。</param>
    /// <param name="clock">今日の日付（催促の判定）。</param>
    /// <param name="exporter">書き出し（<see cref="BackupExporter.Export"/> が最後のバックアップ日時を更新する）。</param>
    /// <param name="share">共有シート。</param>
    /// <param name="dialogs">エラーのダイアログ。</param>
    /// <param name="cacheDirectory">書き出した ZIP を一時的に置くディレクトリ（<c>FileSystem.CacheDirectory</c>）。</param>
    /// <param name="texts">文言。</param>
    /// <param name="zone">最後のバックアップ日時をローカル日付にするタイムゾーン。省略時は端末のタイムゾーン。</param>
    public BackupViewModel(
        RecordRepository repository,
        IClock clock,
        BackupExporter exporter,
        IFileShareService share,
        IDialogService dialogs,
        string cacheDirectory,
        BackupTexts texts,
        TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(share);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentException.ThrowIfNullOrEmpty(cacheDirectory);
        ArgumentNullException.ThrowIfNull(texts);
        texts.Validate();

        // DB には触れない（読み込みは Refresh で）
        _repository = repository;
        _exporter = exporter;
        _reminder = new BackupReminder(repository, clock, zone);
        _share = share;
        _dialogs = dialogs;
        _cacheDirectory = cacheDirectory;
        _texts = texts;
    }

    /// <summary>バックアップを書き出して共有シートで渡せたとき（ホームの催促を消すなど）。</summary>
    public event EventHandler? BackupCompleted;

    /// <summary>最後にバックアップした日時（UTC）。未実施・値が不正なら null。表示はローカル時刻に書式化する。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackedUp))]
    public partial DateTimeOffset? LastBackupAt { get; private set; }

    /// <summary>「バックアップしておく？」を出すか。</summary>
    [ObservableProperty]
    public partial bool ShouldRemind { get; private set; }

    /// <summary>書き出しなどの処理中か（処理中はコマンドを実行できない）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(DismissReminderCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>直近の読み込み・保存に失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    /// <summary>一度でもバックアップしたか。</summary>
    public bool HasBackedUp => LastBackupAt is not null;

    /// <summary>最後のバックアップ日時と催促を読み直す（表示時・復帰時・日付が変わったとき）。</summary>
    public void Refresh() => TryStorage(Load);

    private bool CanRun() => !IsBusy;

    /// <summary>「バックアップを作成」: 作成 → 共有シート → ZIP を消す。</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ExportAsync()
    {
        IsBusy = true;
        try
        {
            string? previous;
            BackupResult result;
            try
            {
                previous = _repository.GetMeta(MetaKeys.LastBackupAt);
                result = _exporter.Export(_cacheDirectory);
            }
            catch (Exception ex) when (StorageFailures.IsStorageFailure(ex))
            {
                await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.ExportFailed, _texts.Ok);
                return;
            }

            bool shared;
            try
            {
                await _share.ShareFileAsync(_texts.ShareTitle, result.FilePath, BackupFormat.ContentType);
                shared = true;
            }
#pragma warning disable CA1031 // 共有シートの失敗はプラットフォームによって型が違うので、どれでも「渡せなかった」として扱う
            catch (Exception)
#pragma warning restore CA1031
            {
                shared = false;
            }
            finally
            {
                BackupExporter.TryDelete(result.FilePath);
            }

            if (!shared)
            {
                // ファイルを渡せていないので、最後のバックアップ日時を元に戻す
                TryStorage(() =>
                {
                    if (previous is null)
                    {
                        _repository.DeleteMeta(MetaKeys.LastBackupAt);
                    }
                    else
                    {
                        _repository.SetMeta(MetaKeys.LastBackupAt, previous);
                    }
                    Load();
                });
                await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.ShareFailed, _texts.Ok);
                return;
            }

            TryStorage(Load);
            BackupCompleted?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>催促の「あとで」: 30日は出さない。</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private void DismissReminder()
    {
        TryStorage(() =>
        {
            _reminder.Dismiss();
            ShouldRemind = false;
        });
    }

    private void Load()
    {
        var lastBackupAt = ParseLastBackupAt(_repository.GetMeta(MetaKeys.LastBackupAt));
        var shouldRemind = _reminder.ShouldRemind();

        LastBackupAt = lastBackupAt;
        ShouldRemind = shouldRemind;
    }

    private static DateTimeOffset? ParseLastBackupAt(string? value) =>
        value is not null
        && DateTimeOffset.TryParseExact(
            value,
            LastBackupAtFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : null;

    /// <summary>読み込み・保存を行い、成功したら true。失敗しても表示中の値は変えない。</summary>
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
