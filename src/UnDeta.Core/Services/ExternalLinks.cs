using System.Text.RegularExpressions;

namespace UnDeta.Core.Services;

/// <summary>
/// OS のブラウザ／メールアプリに渡してよいリンクの判定と、問い合わせ先。
/// WebView の同梱 HTML 内のリンクや「このアプリについて」の問い合わせで使う。
/// </summary>
public static partial class ExternalLinks
{
    /// <summary>問い合わせ先（SPEC「利用規約・プライバシーポリシー」）。</summary>
    public const string ContactEmail = "bacon.dev.6396@gmail.com";

    /// <summary>メールアドレスの最大長（RFC 5321 のパスの上限）。</summary>
    public const int MaxEmailAddressLength = 254;

    /// <summary>件名の最大長。</summary>
    public const int MaxEmailSubjectLength = 200;

    private const char LineSeparator = (char)0x2028;
    private const char ParagraphSeparator = (char)0x2029;

    /// <summary>OS のブラウザで開いてよい URL か。絶対 URL で https、ホストあり、資格情報（user@）なしのものだけ。</summary>
    public static bool IsAllowedWebUri(Uri? uri) =>
        uri is { IsAbsoluteUri: true }
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.UserInfo.Length == 0
        && uri.Host.Length > 0;

    /// <summary>文字列版。解析できない・相対 URL なら false。</summary>
    public static bool IsAllowedWebUri(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && IsAllowedWebUri(uri);

    /// <summary>
    /// メールの宛先として渡してよいか。ASCII の単純な形（local@domain.tld）だけを受け付け、
    /// 空白・改行・<c>?</c> <c>&amp;</c> <c>&lt;&gt;</c> などヘッダーや mailto のパラメータを差し込める文字は拒否する。
    /// </summary>
    public static bool IsValidEmailAddress(string? address) =>
        address is not null
        && address.Length <= MaxEmailAddressLength
        && EmailPattern().IsMatch(address);

    /// <summary>件名として渡してよいか。1行（制御文字・改行・行／段落区切りなし）で、長すぎないもの。</summary>
    public static bool IsValidEmailSubject(string? subject)
    {
        if (subject is null || subject.Length > MaxEmailSubjectLength)
        {
            return false;
        }

        foreach (var c in subject)
        {
            if (char.IsControl(c) || c == LineSeparator || c == ParagraphSeparator)
            {
                return false;
            }
        }

        return true;
    }

    // ローカル部: 英数字と . _ + -（先頭・末尾の . や連続は細かく見ない）。ドメイン: ラベルを . で2つ以上つなぐ
    [GeneratedRegex(@"\A[A-Za-z0-9._+-]+@[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?)+\z", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
