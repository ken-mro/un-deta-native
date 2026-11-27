using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Records;

/// <summary>
/// 状態値（0=未記録, 1=出た, 3=ちょっと出た, 旧値 2=「出てない」は未記録として捨てる）。
/// reference/pwa/src/lib/records.js と SPEC.md のデータ節に合わせる。
/// </summary>
public class RecordStatusTests
{
    [Fact]
    public void Enum_values_match_backup_numbers()
    {
        Assert.Equal(0, (int)RecordStatus.None);
        Assert.Equal(1, (int)RecordStatus.Done);
        Assert.Equal(3, (int)RecordStatus.Little);
        Assert.Equal(3, Enum.GetValues<RecordStatus>().Length);
        Assert.False(Enum.IsDefined(typeof(RecordStatus), 2));
    }

    [Theory]
    [InlineData(RecordStatus.Done, true)]
    [InlineData(RecordStatus.Little, true)]
    [InlineData(RecordStatus.None, false)]
    [InlineData((RecordStatus)2, false)]
    [InlineData((RecordStatus)4, false)]
    [InlineData((RecordStatus)(-1), false)]
    public void IsRecorded_only_done_and_little(RecordStatus status, bool expected)
    {
        Assert.Equal(expected, RecordStatuses.IsRecorded(status));
    }

    [Theory]
    [InlineData(RecordStatus.None, true)]
    [InlineData(RecordStatus.Done, true)]
    [InlineData(RecordStatus.Little, true)]
    [InlineData((RecordStatus)2, false)]
    [InlineData((RecordStatus)4, false)]
    [InlineData((RecordStatus)(-1), false)]
    public void IsDefined_rejects_unknown_enum_values(RecordStatus status, bool expected)
    {
        Assert.Equal(expected, RecordStatuses.IsDefined(status));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(-1, false)]
    [InlineData(int.MaxValue, false)]
    public void IsValidStoredValue_only_1_and_3(long raw, bool expected)
    {
        Assert.Equal(expected, RecordStatuses.IsValidStoredValue(raw));
    }

    [Theory]
    [InlineData(0, RecordStatus.None)]
    [InlineData(1, RecordStatus.Done)]
    [InlineData(2, RecordStatus.None)] // 旧「出てない」は未記録として捨てる
    [InlineData(3, RecordStatus.Little)]
    public void TryNormalize_accepts_0_to_3_and_maps_legacy_2_to_none(long raw, RecordStatus expected)
    {
        Assert.True(RecordStatuses.TryNormalize(raw, out var status));
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(255)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void TryNormalize_rejects_other_values(long raw)
    {
        Assert.False(RecordStatuses.TryNormalize(raw, out var status));
        Assert.Equal(RecordStatus.None, status);
    }

    [Theory]
    [InlineData(RecordStatus.Done, 1)]
    [InlineData(RecordStatus.Little, 3)]
    public void ToStoredValue_returns_number(RecordStatus status, int expected)
    {
        Assert.Equal(expected, RecordStatuses.ToStoredValue(status));
    }

    [Theory]
    [InlineData(RecordStatus.None)]
    [InlineData((RecordStatus)2)]
    [InlineData((RecordStatus)4)]
    public void ToStoredValue_rejects_unrecorded_or_unknown(RecordStatus status)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => RecordStatuses.ToStoredValue(status));
        Assert.Null(ex.ActualValue); // 状態値を例外に含めない
    }

    [Theory]
    [InlineData(1, RecordStatus.Done)]
    [InlineData(3, RecordStatus.Little)]
    public void FromStoredValue_returns_status(long raw, RecordStatus expected)
    {
        Assert.Equal(expected, RecordStatuses.FromStoredValue(raw));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(-1)]
    public void FromStoredValue_rejects_other_values_without_leaking_value(long raw)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => RecordStatuses.FromStoredValue(raw));
        Assert.Null(ex.ActualValue);
        Assert.DoesNotContain(raw.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".", ex.Message);
    }

    [Fact]
    public void Normalize_keeps_done_and_little_and_drops_none_and_legacy_2()
    {
        var input = new Dictionary<string, long>
        {
            ["2026-11-01"] = 1,
            ["2026-11-02"] = 2,
            ["2026-11-03"] = 3,
            ["2026-11-04"] = 0,
        };

        var result = RecordStatuses.Normalize(input);

        Assert.Equal(2, result.Count);
        Assert.Equal(RecordStatus.Done, result["2026-11-01"]);
        Assert.Equal(RecordStatus.Little, result["2026-11-03"]);
        Assert.False(result.ContainsKey("2026-11-02"));
        Assert.False(result.ContainsKey("2026-11-04"));
    }

    [Fact]
    public void Normalize_empty_returns_empty()
    {
        Assert.Empty(RecordStatuses.Normalize(new Dictionary<string, long>()));
    }

    [Fact]
    public void Normalize_result_is_read_only_and_independent_of_input()
    {
        var input = new Dictionary<string, long> { ["2026-11-01"] = 1 };
        var result = RecordStatuses.Normalize(input);
        input["2026-11-02"] = 3;

        Assert.Single(result);
        Assert.False(result is IDictionary<string, RecordStatus> { IsReadOnly: false });
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void Normalize_rejects_invalid_status(long raw)
    {
        var input = new Dictionary<string, long> { ["2026-11-01"] = 1, ["2026-11-02"] = raw };
        var ex = Assert.Throws<FormatException>(() => RecordStatuses.Normalize(input));
        Assert.DoesNotContain("2026-11-02", ex.Message);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("2026/11/01")]
    [InlineData("")]
    public void Normalize_rejects_invalid_date_key(string key)
    {
        var input = new Dictionary<string, long> { [key] = 1 };
        var ex = Assert.Throws<FormatException>(() => RecordStatuses.Normalize(input));
        if (key.Length > 0) Assert.DoesNotContain(key, ex.Message);
    }

    [Fact]
    public void Normalize_rejects_invalid_date_key_even_for_legacy_value()
    {
        var input = new Dictionary<string, long> { ["2026-13-01"] = 2 };
        Assert.Throws<FormatException>(() => RecordStatuses.Normalize(input));
    }

    [Fact]
    public void Normalize_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => RecordStatuses.Normalize(null!));
    }
}
