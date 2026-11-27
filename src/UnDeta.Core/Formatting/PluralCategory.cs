namespace UnDeta.Core.Formatting;

/// <summary>単数／複数の区分（resx で文言を書き分けるときのキーに使う）。</summary>
public enum PluralCategory
{
    /// <summary>単数（英語の 1）。</summary>
    One = 0,

    /// <summary>それ以外（日本語は常にこちら）。</summary>
    Other = 1,
}
