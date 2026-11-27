namespace UnDeta.Core.Storage;

/// <summary>
/// 1段の移行。<paramref name="Sql"/> は固定の SQL で、最後に <c>PRAGMA user_version = {Version}</c> をリテラルで書く
/// （PRAGMA はパラメータを受けないため、文字列連結で組み立てない）。
/// </summary>
/// <param name="Version">この移行を適用したあとのスキーマバージョン。</param>
/// <param name="Sql">適用する SQL（複数文可）。</param>
public sealed record SchemaMigration(int Version, string Sql);
