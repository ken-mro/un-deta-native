namespace UnDeta.Core.Tests;

/// <summary>
/// リポジトリ内のファイルを読むテスト用の補助（読むだけ。書き込まない）。
/// テストの実行ディレクトリから上にたどり、UnDeta.slnx のあるディレクトリをルートとみなす。
/// </summary>
internal static class RepoFiles
{
    private static readonly Lazy<string> RootLazy = new(FindRoot);

    public static string Root => RootLazy.Value;

    public static string PathOf(string relative) =>
        Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    public static string ReadText(string relative) => File.ReadAllText(PathOf(relative));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UnDeta.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("UnDeta.slnx が見つかりません。");
    }
}
