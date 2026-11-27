namespace UnDeta.Core.ViewModels;

/// <summary>
/// 「このアプリについて」と規約・ポリシーの表示の文言（SPEC 7）。App が resx から作って渡す（Core は表示文字列を直書きしない）。
/// </summary>
public sealed record AboutTexts
{
    private readonly string _sectionTitle = null!;
    private readonly string _localOnly = null!;
    private readonly string _notMedical = null!;
    private readonly Func<string, string, string> _version = null!;
    private readonly string _legalHeading = null!;
    private readonly string _termsTitle = null!;
    private readonly string _privacyTitle = null!;
    private readonly string _contactHeading = null!;
    private readonly string _contactButton = null!;
    private readonly string _contactSubject = null!;
    private readonly string _openFailedTitle = null!;
    private readonly Func<string, string> _emailUnavailable = null!;
    private readonly string _browserUnavailable = null!;
    private readonly string _ok = null!;
    private readonly string _back = null!;
    private readonly string _loadError = null!;
    private readonly string _openAbout = null!;

    /// <summary>画面の見出し（「このアプリについて」）。</summary>
    public required string SectionTitle { get => _sectionTitle; init => _sectionTitle = NotNull(value); }

    /// <summary>「データはこの端末の中だけに保存されます」。</summary>
    public required string LocalOnly { get => _localOnly; init => _localOnly = NotNull(value); }

    /// <summary>「医療機器ではありません。診断などを目的としません」程度の短い注意（詳しくは規約）。</summary>
    public required string NotMedical { get => _notMedical; init => _notMedical = NotNull(value); }

    /// <summary>表示バージョンとビルド番号 →「バージョン 1.0.0 (1)」。</summary>
    public required Func<string, string, string> Version { get => _version; init => _version = NotNull(value); }

    /// <summary>規約・ポリシーの見出し。</summary>
    public required string LegalHeading { get => _legalHeading; init => _legalHeading = NotNull(value); }

    /// <summary>「利用規約」（ボタンと表示画面の見出し）。</summary>
    public required string TermsTitle { get => _termsTitle; init => _termsTitle = NotNull(value); }

    /// <summary>「プライバシーポリシー」（ボタンと表示画面の見出し）。</summary>
    public required string PrivacyTitle { get => _privacyTitle; init => _privacyTitle = NotNull(value); }

    /// <summary>問い合わせの見出し。</summary>
    public required string ContactHeading { get => _contactHeading; init => _contactHeading = NotNull(value); }

    /// <summary>「メールで問い合わせる」。</summary>
    public required string ContactButton { get => _contactButton; init => _contactButton = NotNull(value); }

    /// <summary>問い合わせメールの件名（1行。本文は入れない）。</summary>
    public required string ContactSubject { get => _contactSubject; init => _contactSubject = NotNull(value); }

    /// <summary>メールアプリ・ブラウザを開けなかったときのお知らせの見出し。</summary>
    public required string OpenFailedTitle { get => _openFailedTitle; init => _openFailedTitle = NotNull(value); }

    /// <summary>メールアプリがない → 宛先を知らせる文。</summary>
    public required Func<string, string> EmailUnavailable { get => _emailUnavailable; init => _emailUnavailable = NotNull(value); }

    /// <summary>ブラウザを開けなかった。</summary>
    public required string BrowserUnavailable { get => _browserUnavailable; init => _browserUnavailable = NotNull(value); }

    /// <summary>お知らせを閉じるボタン。</summary>
    public required string Ok { get => _ok; init => _ok = NotNull(value); }

    /// <summary>戻るボタンの読み上げ。</summary>
    public required string Back { get => _back; init => _back = NotNull(value); }

    /// <summary>規約・ポリシーを読み込めなかった。</summary>
    public required string LoadError { get => _loadError; init => _loadError = NotNull(value); }

    /// <summary>ホームの下の「このアプリについて」への導線。</summary>
    public required string OpenAbout { get => _openAbout; init => _openAbout = NotNull(value); }

    private static T NotNull<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
