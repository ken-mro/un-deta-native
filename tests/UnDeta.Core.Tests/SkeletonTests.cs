namespace UnDeta.Core.Tests;

// スケルトンの配線確認用。本物のテストが入ったら削除してよい
public class SkeletonTests
{
    [Fact]
    public void Core_is_referenced() => Assert.Equal("un-deta", CoreInfo.AppId);
}
