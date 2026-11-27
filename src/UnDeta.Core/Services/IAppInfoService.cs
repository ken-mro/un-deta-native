namespace UnDeta.Core.Services;

/// <summary>
/// アプリの情報（「このアプリについて」の表示、バックアップの manifest の appVersion）。
/// MAUI の <c>IAppInfo</c> と名前がぶつからないよう別名にしている。
/// </summary>
public interface IAppInfoService
{
    /// <summary>表示バージョン（例: 1.0.0）。</summary>
    string DisplayVersion { get; }

    /// <summary>ビルド番号（例: 1）。</summary>
    string BuildNumber { get; }
}
