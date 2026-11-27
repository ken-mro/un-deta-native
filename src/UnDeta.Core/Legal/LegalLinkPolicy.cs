using UnDeta.Core.Services;

namespace UnDeta.Core.Legal;

/// <summary>WebView の遷移をどう扱うか。</summary>
public enum LegalLinkAction
{
    /// <summary>止める（何も開かない）。</summary>
    Block = 0,

    /// <summary>WebView の中で続けてよい（同梱 HTML の読み込み・ページ内のリンク）。</summary>
    Allow = 1,

    /// <summary>WebView では止めて、OS のブラウザで開く。</summary>
    OpenBrowser = 2,

    /// <summary>WebView では止めて、メールアプリで新規メールを作る。</summary>
    ComposeEmail = 3,
}

/// <summary>遷移の判定結果。</summary>
/// <param name="Action">扱い。</param>
/// <param name="WebUri"><see cref="LegalLinkAction.OpenBrowser"/> のときの URL。</param>
/// <param name="EmailAddress"><see cref="LegalLinkAction.ComposeEmail"/> のときの宛先（件名・本文などのパラメータは捨てる）。</param>
public sealed record LegalLinkDecision(LegalLinkAction Action, Uri? WebUri = null, string? EmailAddress = null)
{
    public static LegalLinkDecision Block { get; } = new(LegalLinkAction.Block);

    public static LegalLinkDecision Allow { get; } = new(LegalLinkAction.Allow);
}

/// <summary>
/// 規約・ポリシーを表示する WebView の遷移の判定（CLAUDE.md: 同梱 HTML だけを表示し、外部 URL への遷移は止めて、
/// ユーザーがタップしたときだけ OS のブラウザで開く）。
/// <list type="bullet">
/// <item>表示前: 同梱 HTML の読み込み（<c>about:</c> と、ホストのない <c>file:</c>）だけを許す</item>
/// <item>表示後: ページ内のリンク（同じ種類の URL でフラグメントつき）は許す。https はブラウザ、mailto は宛先だけを取り出してメールアプリ</item>
/// <item>それ以外（http・javascript・data・intent・別ファイルなど）はすべて止める</item>
/// </list>
/// </summary>
public static class LegalLinkPolicy
{
    private const string MailtoPrefix = "mailto:";

    /// <param name="url">遷移先。</param>
    /// <param name="documentLoaded">同梱 HTML の表示が終わったか（それ以降の遷移はユーザーのタップによるもの）。</param>
    public static LegalLinkDecision Decide(string? url, bool documentLoaded)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return LegalLinkDecision.Block;
        }

        if (documentLoaded && url.StartsWith(MailtoPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return DecideMailto(url);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return LegalLinkDecision.Block;
        }

        if (IsLocalDocument(uri))
        {
            if (!documentLoaded)
            {
                return LegalLinkDecision.Allow;
            }

            return IsInPageLink(uri) ? LegalLinkDecision.Allow : LegalLinkDecision.Block;
        }

        if (documentLoaded && ExternalLinks.IsAllowedWebUri(uri))
        {
            return new LegalLinkDecision(LegalLinkAction.OpenBrowser, WebUri: uri);
        }

        return LegalLinkDecision.Block;
    }

    private static LegalLinkDecision DecideMailto(string url)
    {
        var rest = url[MailtoPrefix.Length..];
        var query = rest.IndexOf('?', StringComparison.Ordinal);
        var encoded = query >= 0 ? rest[..query] : rest;

        string address;
        try
        {
            address = Uri.UnescapeDataString(encoded);
        }
        catch (UriFormatException)
        {
            return LegalLinkDecision.Block;
        }

        return ExternalLinks.IsValidEmailAddress(address)
            ? new LegalLinkDecision(LegalLinkAction.ComposeEmail, EmailAddress: address)
            : LegalLinkDecision.Block;
    }

    // 同梱 HTML の読み込みで使われる URL（Android: file:///android_asset/、iOS: アプリのバンドルの file:、または about:blank）
    private static bool IsLocalDocument(Uri uri) =>
        uri.Scheme == "about"
        || (uri.Scheme == Uri.UriSchemeFile && uri.Host.Length == 0);

    // ページ内のリンク: 文書そのもの（about:blank かディレクトリの file:）にフラグメントがついたもの
    private static bool IsInPageLink(Uri uri)
    {
        if (uri.Fragment.Length <= 1)
        {
            return false;
        }

        return uri.Scheme == "about"
            ? uri.AbsolutePath == "blank"
            : uri.AbsolutePath.EndsWith('/');
    }
}
