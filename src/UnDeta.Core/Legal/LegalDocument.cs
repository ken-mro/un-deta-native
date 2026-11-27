using System.Diagnostics.CodeAnalysis;
using UnDeta.Core.Formatting;

namespace UnDeta.Core.Legal;

/// <summary>アプリ内で表示する規約・ポリシー。</summary>
public enum LegalDocument
{
    /// <summary>利用規約。</summary>
    Terms = 0,

    /// <summary>プライバシーポリシー。</summary>
    Privacy = 1,
}

/// <summary>
/// 規約・ポリシーの同梱 HTML の場所（SPEC: <c>Resources/Raw/legal/terms.ja.html</c> など。
/// MauiAsset は <c>Resources/Raw</c> の接頭辞を外して同梱する）と、画面の遷移で渡す値。
/// </summary>
public static class LegalDocuments
{
    /// <summary>アプリのパッケージ内の相対パス（例: <c>legal/terms.ja.html</c>）。</summary>
    public static string AssetPath(LegalDocument document, DisplayLanguage language) =>
        "legal/" + RouteValue(document) + "." + LanguageSuffix(language) + ".html";

    /// <summary>画面の遷移（クエリ）で渡す値。</summary>
    public static string RouteValue(LegalDocument document) => document switch
    {
        LegalDocument.Terms => "terms",
        LegalDocument.Privacy => "privacy",
        _ => throw new ArgumentOutOfRangeException(nameof(document)),
    };

    /// <summary>遷移で受け取った値を読む。決まった文字（大文字小文字も一致）以外は false。</summary>
    public static bool TryParseRouteValue([NotNullWhen(true)] string? value, out LegalDocument document)
    {
        switch (value)
        {
            case "terms":
                document = LegalDocument.Terms;
                return true;
            case "privacy":
                document = LegalDocument.Privacy;
                return true;
            default:
                document = default;
                return false;
        }
    }

    private static string LanguageSuffix(DisplayLanguage language) => language switch
    {
        DisplayLanguage.Japanese => "ja",
        DisplayLanguage.English => "en",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };
}
