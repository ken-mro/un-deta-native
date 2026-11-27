using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

/// <summary>テスト用のアプリ情報。既定は 1.0.0 (1)。</summary>
public sealed class FakeAppInfoService : IAppInfoService
{
    public string DisplayVersion { get; set; } = "1.0.0";

    public string BuildNumber { get; set; } = "1";
}
