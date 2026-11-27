namespace UnDeta.Core.ViewModels;

/// <summary>
/// バックアップ画面とホームの催促の文言（SPEC「バックアップ」）。App が resx から作って渡す（Core は表示文字列を直書きしない）。
/// ダイアログ・共有シート・ファイル選択の文言は <see cref="BackupTexts"/>（<see cref="BackupViewModel"/> が使う）。
/// </summary>
public sealed record BackupSectionTexts
{
    private readonly string _sectionTitle = null!;
    private readonly string _hint = null!;
    private readonly string _exportHeading = null!;
    private readonly string _exportHint = null!;
    private readonly string _exportButton = null!;
    private readonly Func<DateTimeOffset, string> _lastBackup = null!;
    private readonly string _neverBackedUp = null!;
    private readonly string _restoreHeading = null!;
    private readonly string _restoreHint = null!;
    private readonly string _restoreButton = null!;
    private readonly string _pwaHeading = null!;
    private readonly string _pwaHint = null!;
    private readonly string _pwaPlaceholder = null!;
    private readonly string _pwaImportButton = null!;
    private readonly string _deviceChangeHeading = null!;
    private readonly IReadOnlyList<string> _deviceChangeSteps = null!;
    private readonly string _reminderTitle = null!;
    private readonly string _reminderText = null!;
    private readonly string _reminderGo = null!;
    private readonly string _reminderLater = null!;
    private readonly string _openBackup = null!;
    private readonly string _back = null!;
    private readonly string _storageError = null!;

    /// <summary>画面の見出し（「バックアップ」）。</summary>
    public required string SectionTitle { get => _sectionTitle; init => _sectionTitle = NotNull(value); }

    /// <summary>画面の説明（記録は端末の中だけにあるので、機種変更やもしものときに備える）。</summary>
    public required string Hint { get => _hint; init => _hint = NotNull(value); }

    /// <summary>作成の見出し。</summary>
    public required string ExportHeading { get => _exportHeading; init => _exportHeading = NotNull(value); }

    /// <summary>作成の説明（共有シートで「ファイル」や Google ドライブなどに保存する）。</summary>
    public required string ExportHint { get => _exportHint; init => _exportHint = NotNull(value); }

    /// <summary>「バックアップを作成」。</summary>
    public required string ExportButton { get => _exportButton; init => _exportButton = NotNull(value); }

    /// <summary>最後のバックアップ日時（UTC）→「最後のバックアップ: …」。</summary>
    public required Func<DateTimeOffset, string> LastBackup { get => _lastBackup; init => _lastBackup = NotNull(value); }

    /// <summary>まだバックアップしていない。</summary>
    public required string NeverBackedUp { get => _neverBackedUp; init => _neverBackedUp = NotNull(value); }

    /// <summary>復元の見出し。</summary>
    public required string RestoreHeading { get => _restoreHeading; init => _restoreHeading = NotNull(value); }

    /// <summary>復元の説明（ZIP を選ぶ、内容を確かめてから上書き／統合を選べる）。</summary>
    public required string RestoreHint { get => _restoreHint; init => _restoreHint = NotNull(value); }

    /// <summary>「バックアップから復元」。</summary>
    public required string RestoreButton { get => _restoreButton; init => _restoreButton = NotNull(value); }

    /// <summary>PWA 版からの引っ越しの見出し。</summary>
    public required string PwaHeading { get => _pwaHeading; init => _pwaHeading = NotNull(value); }

    /// <summary>PWA 版からの引っ越しの説明（PWA 版の「コピー」で取った文字列を貼り付ける）。</summary>
    public required string PwaHint { get => _pwaHint; init => _pwaHint = NotNull(value); }

    /// <summary>貼り付け欄のプレースホルダ（読み上げの名前にも使う）。</summary>
    public required string PwaPlaceholder { get => _pwaPlaceholder; init => _pwaPlaceholder = NotNull(value); }

    /// <summary>「読み込む」。</summary>
    public required string PwaImportButton { get => _pwaImportButton; init => _pwaImportButton = NotNull(value); }

    /// <summary>機種変更の手順の見出し。</summary>
    public required string DeviceChangeHeading { get => _deviceChangeHeading; init => _deviceChangeHeading = NotNull(value); }

    /// <summary>機種変更の手順（順に。1つ以上、空の手順は不可）。渡した配列は写して読み取り専用にする。</summary>
    public required IReadOnlyList<string> DeviceChangeSteps
    {
        get => _deviceChangeSteps;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Count == 0 || value.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException("機種変更の手順は1つ以上必要で、空の手順は使えません。", nameof(value));
            }
            _deviceChangeSteps = Array.AsReadOnly(value.ToArray());
        }
    }

    /// <summary>催促の見出し（「バックアップしておく？」）。</summary>
    public required string ReminderTitle { get => _reminderTitle; init => _reminderTitle = NotNull(value); }

    /// <summary>催促の説明。</summary>
    public required string ReminderText { get => _reminderText; init => _reminderText = NotNull(value); }

    /// <summary>催促の「バックアップする」（バックアップ画面へ）。</summary>
    public required string ReminderGo { get => _reminderGo; init => _reminderGo = NotNull(value); }

    /// <summary>催促の「あとで」。</summary>
    public required string ReminderLater { get => _reminderLater; init => _reminderLater = NotNull(value); }

    /// <summary>ホームの下のバックアップ画面への導線。</summary>
    public required string OpenBackup { get => _openBackup; init => _openBackup = NotNull(value); }

    /// <summary>バックアップ画面からホームへ戻るボタンの読み上げ。</summary>
    public required string Back { get => _back; init => _back = NotNull(value); }

    /// <summary>最後のバックアップ日時などを読み込めなかった。</summary>
    public required string StorageError { get => _storageError; init => _storageError = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
