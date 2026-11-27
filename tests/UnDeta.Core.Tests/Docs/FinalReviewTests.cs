using System.Text.RegularExpressions;

namespace UnDeta.Core.Tests.Docs;

/// <summary>
/// 最終レビューの照合表（docs/final-review.md）。SPEC.md の全セクションを照合していること、
/// 表に書いた実装・テストのパスが実在すること、判定が決めた言葉だけで「未実装」が残っていないことを確かめる。
/// </summary>
public sealed class FinalReviewTests
{
    private const string ReviewPath = "docs/final-review.md";

    private static readonly string[] AllowedVerdicts = ["満たす", "満たす（実機確認は人間）", "人間の判断"];

    private static string Review => RepoFiles.ReadText(ReviewPath);

    private static IEnumerable<string[]> Rows() =>
        Review.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith('|') && !l.StartsWith("|--", StringComparison.Ordinal) && !l.StartsWith("| SPEC", StringComparison.Ordinal))
            .Select(l => l.Trim('|').Split('|').Select(c => c.Trim()).ToArray());

    [Fact]
    public void Review_file_exists()
    {
        Assert.True(File.Exists(RepoFiles.PathOf(ReviewPath)), ReviewPath);
    }

    public static TheoryData<string> SpecSections()
    {
        var data = new TheoryData<string>();
        foreach (Match m in Regex.Matches(RepoFiles.ReadText("SPEC.md"), @"^## (.+?)\s*$", RegexOptions.Multiline))
        {
            data.Add(m.Groups[1].Value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SpecSections))]
    public void Every_spec_section_has_a_heading_in_the_review(string section)
    {
        Assert.Contains($"## {section}", Review);
    }

    [Fact]
    public void Every_row_has_four_columns_and_an_allowed_verdict()
    {
        var rows = Rows().ToList();
        Assert.True(rows.Count >= 60, $"rows: {rows.Count}");
        foreach (var row in rows)
        {
            Assert.True(row.Length == 4, string.Join(" | ", row));
            Assert.Contains(row[1], AllowedVerdicts);
        }
    }

    [Fact]
    public void Nothing_is_left_unimplemented()
    {
        Assert.DoesNotContain("未実装", string.Join("\n", Rows().Select(r => r[1])));
    }

    [Fact]
    public void Human_items_are_in_human_todo()
    {
        // 「人間の判断」「実機確認は人間」とした行は HUMAN_TODO.md に書いてあること（行の4列目に HUMAN_TODO と書く）
        foreach (var row in Rows().Where(r => r[1] != "満たす"))
        {
            Assert.Contains("HUMAN_TODO", row[3]);
        }
    }

    [Fact]
    public void Referenced_paths_exist()
    {
        var paths = Regex.Matches(Review, @"`([^`\s]+/[^`\s]+)`")
            .Select(m => m.Groups[1].Value)
            .Where(p => !p.Contains('*') && !p.StartsWith("http", StringComparison.Ordinal))
            .Distinct()
            .ToList();
        Assert.NotEmpty(paths);
        foreach (var path in paths)
        {
            var full = RepoFiles.PathOf(path.TrimEnd('/'));
            Assert.True(File.Exists(full) || Directory.Exists(full), path);
        }
    }
}
