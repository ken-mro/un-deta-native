using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>アプリのバージョン（MAUI の <c>AppInfo</c>）。</summary>
public sealed class MauiAppInfoService : IAppInfoService
{
    public string DisplayVersion => AppInfo.Current.VersionString;

    public string BuildNumber => AppInfo.Current.BuildString;
}
