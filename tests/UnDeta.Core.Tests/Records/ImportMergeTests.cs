using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Records;

/// <summary>
/// 読み込みの「上書き」「統合」と衝突の検出。reference/pwa/src/lib/import-merge.js と同じ仕様:
/// 衝突 = 同じ日に両方とも記録があり、値が異なる日。統合では未記録は相手の記録を消さず、
/// 衝突日の扱い（読み込む側を優先／今の記録を優先）は必ず指定する。
/// </summary>
public sealed class ImportMergeTests
{
    private const RecordStatus Done = RecordStatus.Done;
    private const RecordStatus Little = RecordStatus.Little;

    private static Dictionary<string, RecordStatus> R(params (string Date, RecordStatus Status)[] items) =>
        items.ToDictionary(i => i.Date, i => i.Status, StringComparer.Ordinal);

    // ---- Analyze ----

    [Fact]
    public void Analyze_counts_added_same_conflicts_and_only_current()
    {
        var current = R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Done), ("2026-11-04", Done));
        var incoming = R(("2026-11-02", Little), ("2026-11-03", Little), ("2026-11-05", Done), ("2026-11-06", Little));

        var a = ImportMerge.Analyze(current, incoming);

        Assert.Equal(2, a.Added);
        Assert.Equal(1, a.Same);
        Assert.Equal(2, a.OnlyCurrent);
        Assert.Equal([new RecordConflict("2026-11-03", Done, Little)], a.Conflicts);
        Assert.True(a.HasConflicts);
    }

    [Fact]
    public void Analyze_detects_both_directions_of_conflict()
    {
        var current = R(("2026-11-01", Done), ("2026-11-02", Little));
        var incoming = R(("2026-11-01", Little), ("2026-11-02", Done));

        var a = ImportMerge.Analyze(current, incoming);

        Assert.Equal(
            [new RecordConflict("2026-11-01", Done, Little), new RecordConflict("2026-11-02", Little, Done)],
            a.Conflicts);
        Assert.Equal(0, a.Added);
        Assert.Equal(0, a.Same);
        Assert.Equal(0, a.OnlyCurrent);
    }

    [Fact]
    public void Analyze_lists_conflicts_in_date_order()
    {
        var current = R(("2026-12-31", Done), ("2026-01-01", Done), ("2025-06-15", Little));
        var incoming = R(("2026-01-01", Little), ("2025-06-15", Done), ("2026-12-31", Little));

        var dates = ImportMerge.Analyze(current, incoming).Conflicts.Select(c => c.Date);

        Assert.Equal(["2025-06-15", "2026-01-01", "2026-12-31"], dates);
    }

    [Fact]
    public void Analyze_with_no_overlap_has_no_conflicts()
    {
        var a = ImportMerge.Analyze(R(("2026-11-01", Done)), R(("2026-11-02", Little)));

        Assert.Equal(1, a.Added);
        Assert.Equal(0, a.Same);
        Assert.Equal(1, a.OnlyCurrent);
        Assert.Empty(a.Conflicts);
        Assert.False(a.HasConflicts);
    }

    [Fact]
    public void Analyze_of_identical_sets_is_all_same()
    {
        var records = R(("2026-11-01", Done), ("2026-11-02", Little));
        var a = ImportMerge.Analyze(records, records);

        Assert.Equal(new ImportAnalysis(0, 2, [], 0), a);
    }

    [Fact]
    public void Analyze_of_empty_sets()
    {
        Assert.Equal(new ImportAnalysis(0, 0, [], 0), ImportMerge.Analyze(R(), R()));
        Assert.Equal(new ImportAnalysis(0, 0, [], 1), ImportMerge.Analyze(R(("2026-11-01", Done)), R()));
        Assert.Equal(new ImportAnalysis(1, 0, [], 0), ImportMerge.Analyze(R(), R(("2026-11-01", Done))));
    }

    [Fact]
    public void Analyze_conflicts_list_is_read_only()
    {
        var a = ImportMerge.Analyze(R(("2026-11-01", Done)), R(("2026-11-01", Little)));
        Assert.False(a.Conflicts is List<RecordConflict>);
        Assert.Throws<NotSupportedException>(() => ((IList<RecordConflict>)a.Conflicts).Add(new RecordConflict("2026-11-02", Done, Little)));
    }

    // ---- Overwrite ----

    [Fact]
    public void Overwrite_replaces_with_incoming()
    {
        var current = R(("2026-11-01", Done), ("2026-11-02", Little));
        var incoming = R(("2026-11-02", Done), ("2026-11-03", Little));

        var result = ImportMerge.Overwrite(current, incoming);

        Assert.Equal(R(("2026-11-02", Done), ("2026-11-03", Little)), result);
    }

    [Fact]
    public void Overwrite_with_empty_incoming_clears_everything()
    {
        Assert.Empty(ImportMerge.Overwrite(R(("2026-11-01", Done)), R()));
    }

    [Fact]
    public void Overwrite_returns_a_copy_sorted_by_date()
    {
        var incoming = R(("2026-11-03", Done), ("2026-11-01", Little));
        var result = ImportMerge.Overwrite(R(), incoming);

        incoming["2026-11-02"] = Done;

        Assert.Equal(["2026-11-01", "2026-11-03"], result.Keys);
    }

    // ---- Merge ----

    [Fact]
    public void Merge_prefer_incoming_takes_incoming_on_conflict()
    {
        var current = R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-04", Done));
        var incoming = R(("2026-11-02", Done), ("2026-11-03", Little), ("2026-11-04", Done));

        var result = ImportMerge.Merge(current, incoming, ConflictResolution.PreferIncoming);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Done), ("2026-11-03", Little), ("2026-11-04", Done)), result);
    }

    [Fact]
    public void Merge_prefer_current_keeps_current_on_conflict()
    {
        var current = R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-04", Done));
        var incoming = R(("2026-11-02", Done), ("2026-11-03", Little), ("2026-11-04", Done));

        var result = ImportMerge.Merge(current, incoming, ConflictResolution.PreferCurrent);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little), ("2026-11-03", Little), ("2026-11-04", Done)), result);
    }

    [Theory]
    [InlineData(ConflictResolution.PreferIncoming)]
    [InlineData(ConflictResolution.PreferCurrent)]
    public void Merge_never_removes_records_of_either_side(ConflictResolution resolution)
    {
        var current = R(("2026-11-01", Done));
        var incoming = R(("2026-11-02", Little));

        var result = ImportMerge.Merge(current, incoming, resolution);

        Assert.Equal(R(("2026-11-01", Done), ("2026-11-02", Little)), result);
    }

    [Theory]
    [InlineData(ConflictResolution.PreferIncoming)]
    [InlineData(ConflictResolution.PreferCurrent)]
    public void Merge_result_is_sorted_and_independent_of_inputs(ConflictResolution resolution)
    {
        var current = R(("2026-11-05", Done), ("2025-01-01", Little));
        var incoming = R(("2026-11-01", Little));

        var result = ImportMerge.Merge(current, incoming, resolution);
        current.Clear();
        incoming.Clear();

        Assert.Equal(["2025-01-01", "2026-11-01", "2026-11-05"], result.Keys);
    }

    [Fact]
    public void Merge_rejects_undefined_resolution()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ImportMerge.Merge(R(), R(), (ConflictResolution)99));
    }

    // ---- 入力の検証 ----

    public static TheoryData<RecordStatus> NotRecordedStatuses => [RecordStatus.None, (RecordStatus)2, (RecordStatus)4, (RecordStatus)(-1)];

    [Theory]
    [MemberData(nameof(NotRecordedStatuses))]
    public void Rejects_statuses_other_than_done_or_little(RecordStatus bad)
    {
        var good = R(("2026-11-01", Done));
        var badSet = R(("2026-11-02", bad));

        Assert.Throws<ArgumentException>(() => ImportMerge.Analyze(good, badSet));
        Assert.Throws<ArgumentException>(() => ImportMerge.Analyze(badSet, good));
        Assert.Throws<ArgumentException>(() => ImportMerge.Overwrite(good, badSet));
        Assert.Throws<ArgumentException>(() => ImportMerge.Merge(good, badSet, ConflictResolution.PreferIncoming));
        Assert.Throws<ArgumentException>(() => ImportMerge.Merge(badSet, good, ConflictResolution.PreferCurrent));
    }

    [Theory]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    [InlineData("2026/11/01")]
    [InlineData("")]
    public void Rejects_invalid_date_keys(string bad)
    {
        var good = R(("2026-11-01", Done));
        var badSet = R((bad, Done));

        Assert.Throws<ArgumentException>(() => ImportMerge.Analyze(good, badSet));
        Assert.Throws<ArgumentException>(() => ImportMerge.Analyze(badSet, good));
        Assert.Throws<ArgumentException>(() => ImportMerge.Overwrite(good, badSet));
        Assert.Throws<ArgumentException>(() => ImportMerge.Merge(good, badSet, ConflictResolution.PreferIncoming));
    }

    [Fact]
    public void Validation_message_does_not_contain_the_value()
    {
        var ex = Assert.Throws<ArgumentException>(() => ImportMerge.Analyze(R(), R(("2026-02-30", Done))));
        Assert.DoesNotContain("2026-02-30", ex.Message);
    }

    [Fact]
    public void Rejects_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => ImportMerge.Analyze(null!, R()));
        Assert.Throws<ArgumentNullException>(() => ImportMerge.Analyze(R(), null!));
        Assert.Throws<ArgumentNullException>(() => ImportMerge.Overwrite(R(), null!));
        Assert.Throws<ArgumentNullException>(() => ImportMerge.Merge(null!, R(), ConflictResolution.PreferCurrent));
    }
}
