using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;
using UnDeta.Core.Services;
using UnDeta.Core.Storage;
using UnDeta.Core.Time;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// バックアップ画面（SPEC「バックアップ」）。
/// <list type="bullet">
/// <item>書き出し: ZIP を <c>cacheDirectory</c> に作り、共有シートで渡す。渡せなかった ZIP はすぐ消す。
/// 渡せた ZIP は、受け取る側があとから読む（Android の共有シートはすぐ返り、保存先のアプリは選ばれてから読む）ので残し、
/// 次の書き出しの前と次回起動時（<see cref="Startup.AppSession"/>）に消す</item>
/// <item>最後のバックアップ日時（<see cref="MetaKeys.LastBackupAt"/>）の表示と、書き出し成功時の更新。
/// 共有シートで渡せなかったら（例外）元の値に戻す（ファイルを渡せていないのでバックアップしたことにしない）</item>
/// <item>催促（<see cref="BackupReminder"/>）の表示と「あとで」</item>
/// <item>復元: ZIP を選ぶ → 検証（<see cref="BackupReader"/>）→ 内容（件数・最初と最後の日付）を見せて「上書き」「統合」を選ぶ →
/// 統合で衝突があればどちらを優先するか選ぶ → 自動退避してから適用（<see cref="BackupRestorer"/>）→
/// <see cref="RecordsChanged"/> でほかの画面に知らせる。途中のキャンセル・失敗では何も変えない</item>
/// <item>PWA 版からの引っ越し: 貼り付けた文字列（<see cref="PwaBackupText"/>）をデコード（<see cref="PwaBackupString"/>）し、
/// 以降は ZIP の復元と同じ流れ。読めなければ理由ごとの文言を出し、入力は直せるよう残す。適用できたら入力を空にする</item>
/// </list>
/// 処理中（<see cref="IsBusy"/>）はコマンドを実行できない。保存の失敗は例外にせず、
/// 読み込みは <see cref="HasStorageError"/>、書き出し・共有はダイアログで伝える（記録データはログ・例外・文言に出さない）。
/// </summary>
public sealed partial class BackupViewModel : ObservableObject
{
    private const string LastBackupAtFormat = "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'";

    private readonly RecordRepository _repository;
    private readonly BackupExporter _exporter;
    private readonly BackupRestorer _restorer;
    private readonly BackupReminder _reminder;
    private readonly IFileShareService _share;
    private readonly IFilePickerService _picker;
    private readonly IDialogService _dialogs;
    private readonly string _cacheDirectory;
    private readonly BackupTexts _texts;
    private string _pwaBackupText = "";

    /// <param name="repository">記録と meta。</param>
    /// <param name="clock">今日の日付（催促の判定）。</param>
    /// <param name="exporter">書き出し（<see cref="BackupExporter.Export"/> が最後のバックアップ日時を更新する）。</param>
    /// <param name="restorer">復元の適用（適用前に自動退避する）。</param>
    /// <param name="share">共有シート。</param>
    /// <param name="picker">復元するファイルの選択。</param>
    /// <param name="dialogs">確認・エラーのダイアログ。</param>
    /// <param name="cacheDirectory">書き出した ZIP や、復元で検証する DB を一時的に置くディレクトリ（<c>FileSystem.CacheDirectory</c>）。</param>
    /// <param name="texts">文言。</param>
    /// <param name="zone">最後のバックアップ日時をローカル日付にするタイムゾーン。省略時は端末のタイムゾーン。</param>
    public BackupViewModel(
        RecordRepository repository,
        IClock clock,
        BackupExporter exporter,
        BackupRestorer restorer,
        IFileShareService share,
        IFilePickerService picker,
        IDialogService dialogs,
        string cacheDirectory,
        BackupTexts texts,
        TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(restorer);
        ArgumentNullException.ThrowIfNull(share);
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentException.ThrowIfNullOrEmpty(cacheDirectory);
        ArgumentNullException.ThrowIfNull(texts);
        texts.Validate();

        // DB には触れない（読み込みは Refresh で）
        _repository = repository;
        _exporter = exporter;
        _restorer = restorer;
        _reminder = new BackupReminder(repository, clock, zone);
        _share = share;
        _picker = picker;
        _dialogs = dialogs;
        _cacheDirectory = cacheDirectory;
        _texts = texts;
    }

    /// <summary>バックアップを書き出して共有シートで渡せたとき（ホームの催促を消すなど）。</summary>
    public event EventHandler? BackupCompleted;

    /// <summary>復元で記録が変わったとき（ホーム・カレンダー・ヒートマップが読み直す）。</summary>
    public event EventHandler? RecordsChanged;

    /// <summary>最後にバックアップした日時（UTC）。未実施・値が不正なら null。表示はローカル時刻に書式化する。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackedUp))]
    public partial DateTimeOffset? LastBackupAt { get; private set; }

    /// <summary>「バックアップしておく？」を出すか。</summary>
    [ObservableProperty]
    public partial bool ShouldRemind { get; private set; }

    /// <summary>書き出しなどの処理中か（処理中はコマンドを実行できない）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(RestoreCommand), nameof(ImportPwaStringCommand), nameof(DismissReminderCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>直近の読み込み・保存に失敗したか。次に成功すると false に戻る。</summary>
    [ObservableProperty]
    public partial bool HasStorageError { get; private set; }

    /// <summary>PWA 版のバックアップ文字列の入力欄（貼り付け）。null は空にする。</summary>
    public string PwaBackupText
    {
        get => _pwaBackupText;
        set => SetProperty(ref _pwaBackupText, value ?? "");
    }

    /// <summary>一度でもバックアップしたか。</summary>
    public bool HasBackedUp => LastBackupAt is not null;

    /// <summary>最後のバックアップ日時と催促を読み直す（表示時・復帰時・日付が変わったとき）。</summary>
    public void Refresh() => TryStorage(Load);

    private bool CanRun() => !IsBusy;

    /// <summary>「バックアップを作成」: 前回の ZIP を消す → 作成 → 共有シート（渡せなければ ZIP を消す）。</summary>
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
                // 前回渡した ZIP（受け取る側はもう読み終えている）と作業ファイルの残りを消してから作る
                BackupExporter.DeleteTemporaryFiles(_cacheDirectory);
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

            if (!shared)
            {
                BackupExporter.TryDelete(result.FilePath);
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

    /// <summary>「バックアップから復元」: 選択 → 検証 → 内容の確認 → 上書き／統合 → 衝突の確認 → 自動退避 → 適用。</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RestoreAsync()
    {
        IsBusy = true;
        try
        {
            var contents = await PickAndLoadAsync();
            if (contents is null)
            {
                return;
            }

            await ConfirmAndApplyAsync(contents.Records, contents.FirstDate, contents.LastDate);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>「PWA 版から読み込む」: 入力した文字列をデコード → 以降は ZIP の復元と同じ流れ。</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ImportPwaStringAsync()
    {
        IsBusy = true;
        try
        {
            IReadOnlyDictionary<string, RecordStatus> records;
            try
            {
                records = PwaBackupString.Decode(PwaBackupText);
            }
            catch (PwaBackupStringException ex)
            {
                await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.PwaStringInvalid(ex.Error), _texts.Ok);
                return;
            }

            // Decode の結果は日付キーの昇順
            DateOnly? first = records.Count > 0 ? DateKey.Parse(records.Keys.First()) : null;
            DateOnly? last = records.Count > 0 ? DateKey.Parse(records.Keys.Last()) : null;
            if (await ConfirmAndApplyAsync(records, first, last))
            {
                PwaBackupText = "";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// 内容を見せて「上書き」「統合」を選ばせ、統合で衝突があれば優先する側を選ばせて、自動退避してから適用する。
    /// 適用できたら true（キャンセル・失敗は false で、何も変えていない）。
    /// </summary>
    private async Task<bool> ConfirmAndApplyAsync(IReadOnlyDictionary<string, RecordStatus> records, DateOnly? firstDate, DateOnly? lastDate)
    {
        var choice = await _dialogs.ChooseAsync(
            _texts.RestoreSummary(records.Count, firstDate, lastDate),
            _texts.Cancel,
            [_texts.Overwrite, _texts.Merge],
            destructiveIndex: 0);
        if (choice is not { } chosen)
        {
            return false;
        }

        if (chosen == 0)
        {
            return await ApplyAsync(() => _restorer.Overwrite(records));
        }

        ImportAnalysis analysis;
        try
        {
            analysis = _repository.AnalyzeImport(records);
        }
        catch (Exception ex) when (StorageFailures.IsStorageFailure(ex))
        {
            await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.RestoreFailed, _texts.Ok);
            return false;
        }

        var resolution = ConflictResolution.PreferIncoming;
        if (analysis.HasConflicts)
        {
            var preference = await _dialogs.ChooseAsync(
                _texts.ConflictSummary(analysis.Conflicts.Count),
                _texts.Cancel,
                [_texts.PreferIncoming, _texts.PreferCurrent]);
            if (preference is not { } preferred)
            {
                return false;
            }
            resolution = preferred == 0 ? ConflictResolution.PreferIncoming : ConflictResolution.PreferCurrent;
        }

        return await ApplyAsync(() => _restorer.Merge(records, resolution));
    }

    /// <summary>ファイルを選んで検証する。キャンセル・失敗なら null（失敗はダイアログで伝える）。</summary>
    private async Task<BackupContents?> PickAndLoadAsync()
    {
        try
        {
            var file = await _picker.PickBackupFileAsync(_texts.PickTitle);
            if (file is null)
            {
                return null;
            }

            await using var stream = await file.OpenReadAsync();
            // 20MB までの読み込みとハッシュ・整合性の検証は重いので、UI スレッドの外で行う
            return await Task.Run(() => BackupReader.Load(stream, _cacheDirectory));
        }
        catch (BackupValidationException ex)
        {
            await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.ValidationFailed(ex.Error), _texts.Ok);
            return null;
        }
#pragma warning disable CA1031 // ファイル選択・読み込みの失敗はプラットフォームによって型が違うので、どれでも「開けなかった」として扱う
        catch (Exception)
#pragma warning restore CA1031
        {
            await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.OpenFailed, _texts.Ok);
            return null;
        }
    }

    /// <summary>自動退避してから適用し、成功したら読み直してほかの画面に知らせて true を返す。</summary>
    private async Task<bool> ApplyAsync(Action apply)
    {
        try
        {
            apply();
        }
        catch (SafetyBackupException)
        {
            await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.SafetyBackupFailed, _texts.Ok);
            return false;
        }
        catch (Exception ex) when (StorageFailures.IsStorageFailure(ex))
        {
            await _dialogs.AlertAsync(_texts.ErrorTitle, _texts.RestoreFailed, _texts.Ok);
            return false;
        }

        TryStorage(Load);
        RecordsChanged?.Invoke(this, EventArgs.Empty);
        await _dialogs.AlertAsync(_texts.RestoreCompletedTitle, _texts.RestoreCompleted, _texts.Ok);
        return true;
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
