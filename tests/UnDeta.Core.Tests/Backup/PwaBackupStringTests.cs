using System.Text;
using System.Text.Json;
using UnDeta.Core.Backup;
using UnDeta.Core.Records;

namespace UnDeta.Core.Tests.Backup;

/// <summary>
/// PWA 版のバックアップ文字列（v1）のデコード。reference/pwa/src/lib/backup-codec.js の decodeBackup と同じ振る舞い。
/// 互換性は reference/pwa/backup-string-vectors.json（テストの出力先にリンクでコピー）の全ケースで固定する。
/// </summary>
public class PwaBackupStringTests
{
    private const int MaxDay = 2932896; // 1970-01-01 から 9999-12-31 までの日数

    // ---- テストベクタ ----

    private static readonly Lazy<JsonDocument> Vectors = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestVectors", "backup-string-vectors.json"))));

    private static JsonElement Section(string name) => Vectors.Value.RootElement.GetProperty(name);

    private static JsonElement Find(string section, string name) =>
        Section(section).EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);

    private static Dictionary<string, int> ToMap(JsonElement obj) =>
        obj.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32(), StringComparer.Ordinal);

    public static TheoryData<string> CaseNames() => Names("cases");

    public static TheoryData<string> InvalidNames() => Names("invalid");

    public static TheoryData<string> LegacyNames() => Names("legacy");

    private static TheoryData<string> Names(string section)
    {
        var data = new TheoryData<string>();
        foreach (var e in Section(section).EnumerateArray())
        {
            data.Add(e.GetProperty("name").GetString()!);
        }
        return data;
    }

    [Fact]
    public void Vector_file_is_loaded_with_all_sections()
    {
        Assert.Equal("un-deta PWA backup string v1", Section("format").GetString());
        Assert.Equal(6, Section("cases").GetArrayLength());
        Assert.Equal(4, Section("invalid").GetArrayLength());
        Assert.Equal(1, Section("legacy").GetArrayLength());
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Decodes_every_valid_vector_to_its_records(string name)
    {
        var vector = Find("cases", name);
        var expected = ToMap(vector.GetProperty("records"));
        var encoded = vector.GetProperty("encoded").GetString()!;

        var raw = PwaBackupString.DecodeRaw(encoded);
        Assert.Equal(expected, raw.ToDictionary(StringComparer.Ordinal));

        var records = PwaBackupString.Decode(encoded);
        Assert.Equal(
            expected.ToDictionary(p => p.Key, p => (RecordStatus)p.Value, StringComparer.Ordinal),
            records.ToDictionary(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void Rejects_every_invalid_vector_with_the_same_error(string name)
    {
        var vector = Find("invalid", name);
        var expected = vector.GetProperty("error").GetString() switch
        {
            "EMPTY" => PwaBackupStringError.Empty,
            "TOO_LONG" => PwaBackupStringError.TooLong,
            "MALFORMED" => PwaBackupStringError.Malformed,
            "UNKNOWN_VERSION" => PwaBackupStringError.UnknownVersion,
            "CHECKSUM" => PwaBackupStringError.Checksum,
            var other => throw new InvalidOperationException("unknown error code " + other),
        };

        AssertError(expected, vector.GetProperty("input").GetString());
    }

    [Theory]
    [MemberData(nameof(LegacyNames))]
    public void Legacy_not_yet_value_is_kept_raw_but_dropped_after_normalize(string name)
    {
        var vector = Find("legacy", name);
        var encoded = vector.GetProperty("encoded").GetString()!;

        Assert.Equal(
            ToMap(vector.GetProperty("rawDecoded")),
            PwaBackupString.DecodeRaw(encoded).ToDictionary(StringComparer.Ordinal));
        Assert.Equal(
            ToMap(vector.GetProperty("expectedAfterNormalize")).ToDictionary(p => p.Key, p => (RecordStatus)p.Value, StringComparer.Ordinal),
            PwaBackupString.Decode(encoded).ToDictionary(StringComparer.Ordinal));
    }

    // ---- 結果の形 ----

    [Fact]
    public void Result_is_ordered_by_date_and_read_only()
    {
        var records = PwaBackupString.Decode(Find("cases", "mixed-gaps").GetProperty("encoded").GetString()!);

        Assert.Equal(["2023-12-30", "2024-01-02", "2024-02-29", "2024-03-10"], records.Keys.ToArray());
        Assert.False(records is IDictionary<string, RecordStatus> { IsReadOnly: false });
        Assert.False(PwaBackupString.DecodeRaw("1AE1QObQ") is IDictionary<string, int> { IsReadOnly: false });
    }

    [Fact]
    public void Version_only_is_empty()
    {
        Assert.Empty(PwaBackupString.Decode("1"));
        Assert.Empty(PwaBackupString.DecodeRaw("1"));
    }

    [Fact]
    public void Only_legacy_values_decode_to_no_records()
    {
        var encoded = Build(0, 0b10_10_10_10);

        Assert.Equal(4, PwaBackupString.DecodeRaw(encoded).Count);
        Assert.Empty(PwaBackupString.Decode(encoded));
    }

    [Fact]
    public void Builder_in_this_test_matches_the_vectors()
    {
        // 2024-03-10 = 19792 日目、「出た」
        Assert.Equal("1AE1QARw", Build(19792, 0b01));
        Assert.Equal("1AE1QObQ", Build(19792, 0b11_10_01));
    }

    // ---- 空白・長さ ----

    [Theory]
    [InlineData(" ")]
    [InlineData("\n\r\t")]
    [InlineData("\u3000")]
    [InlineData("\u00a0\ufeff\u2028\u2029\v\f")]
    public void Whitespace_only_is_empty(string input)
    {
        AssertError(PwaBackupStringError.Empty, input);
    }

    [Fact]
    public void Null_is_empty()
    {
        AssertError(PwaBackupStringError.Empty, null);
    }

    [Theory]
    [InlineData("1AE1\nQARw")]
    [InlineData("  1AE1QARw  \n")]
    [InlineData("1 A E 1 Q A R w")]
    [InlineData("1AE1\r\nQA\tRw")]
    [InlineData("\u30001AE1\u00a0QARw\u3000")] // 全角スペース・ノーブレークスペース
    [InlineData("\ufeff1AE1QARw")] // BOM
    [InlineData("1AE1\u2028QARw\u2029")] // 行区切り・段落区切り
    [InlineData("1AE1\u2003QARw\u202f")] // その他の Unicode の空白（Zs）
    public void Whitespace_anywhere_is_ignored(string input)
    {
        Assert.Equal(
            new Dictionary<string, RecordStatus>(StringComparer.Ordinal) { ["2024-03-10"] = RecordStatus.Done },
            PwaBackupString.Decode(input).ToDictionary(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("1AE1\u0085QARw")] // NEL は JS の \s に含まれない
    [InlineData("1AE1\u200bQARw")] // ゼロ幅スペースも空白ではない
    public void Characters_that_are_not_js_whitespace_are_malformed(string input)
    {
        AssertError(PwaBackupStringError.Malformed, input);
    }

    [Fact]
    public void Exactly_max_length_is_accepted()
    {
        // ゼロのバイト列は CRC も 0 なので、"1" + "A"×49999 は正しい空の文字列
        var input = "1" + new string('A', 49_999);
        Assert.Equal(50_000, input.Length);

        Assert.Empty(PwaBackupString.Decode(input));
    }

    [Fact]
    public void Longer_than_max_length_after_removing_whitespace_is_too_long()
    {
        AssertError(PwaBackupStringError.TooLong, "1" + new string('A', 50_000));
    }

    [Fact]
    public void Input_longer_than_twice_max_length_is_too_long_even_if_mostly_whitespace()
    {
        AssertError(PwaBackupStringError.TooLong, "1AE1QARw" + new string(' ', 100_000));
    }

    [Fact]
    public void Input_of_twice_max_length_with_whitespace_is_checked_after_removing_it()
    {
        Assert.Single(PwaBackupString.Decode("1AE1QARw" + new string(' ', 100_000 - 8)));
        AssertError(PwaBackupStringError.Empty, new string(' ', 100_000));
    }

    // ---- 文字・版 ----

    [Theory]
    [InlineData("1AE1QAR+")] // 標準の base64 の文字は使わない
    [InlineData("1AE1QAR/")]
    [InlineData("1AE1QA==")] // パディングもない
    [InlineData("1AE1QARｗ")] // 全角英字
    [InlineData("１AE1QARw")] // 全角数字
    [InlineData("1AE1QARw.")]
    [InlineData("1AE1QARé")]
    public void Characters_outside_base64url_are_malformed(string input)
    {
        AssertError(PwaBackupStringError.Malformed, input);
    }

    [Theory]
    [InlineData("0AE1QARw")]
    [InlineData("2")]
    [InlineData("9AAAA")]
    [InlineData("AE1QARw")]
    [InlineData("-AAAA")]
    public void Unknown_version_is_rejected(string input)
    {
        AssertError(PwaBackupStringError.UnknownVersion, input);
    }

    [Fact]
    public void Bad_characters_are_reported_before_the_version()
    {
        AssertError(PwaBackupStringError.Malformed, "2abc!");
    }

    // ---- バイト列 ----

    [Theory]
    [InlineData("1A")] // 余り 1 文字は base64url として不正
    [InlineData("1AAAAA")]
    [InlineData("1AE1QARwAA")]
    public void Payload_length_with_remainder_one_is_malformed(string input)
    {
        AssertError(PwaBackupStringError.Malformed, input);
    }

    [Theory]
    [InlineData("1AA")] // 1 バイト
    [InlineData("1AAA")] // 2 バイト
    [InlineData("1AAAA")] // 3 バイト（開始日だけで CRC がない）
    public void Fewer_than_four_bytes_is_malformed(string input)
    {
        AssertError(PwaBackupStringError.Malformed, input);
    }

    [Fact]
    public void Trailing_unused_bits_are_ignored()
    {
        // "w" = 110000、"x" = 110001。最後の文字の下位 2 ビットは使われない
        Assert.Equal(
            PwaBackupString.DecodeRaw("1AE1QARw").ToDictionary(StringComparer.Ordinal),
            PwaBackupString.DecodeRaw("1AE1QARx").ToDictionary(StringComparer.Ordinal));
    }

    [Fact]
    public void Altered_data_fails_the_checksum()
    {
        AssertError(PwaBackupStringError.Checksum, "1AE1QAxw");
        AssertError(PwaBackupStringError.Checksum, "1AE1QARg"); // CRC のバイトだけ違う
    }

    [Fact]
    public void Trailing_zero_bytes_are_allowed()
    {
        var records = PwaBackupString.Decode(Build(19792, 0b01, 0, 0, 0));

        Assert.Equal(["2024-03-10"], records.Keys.ToArray());
    }

    [Fact]
    public void Each_of_the_four_days_in_a_byte_is_read_from_the_low_bits()
    {
        var raw = PwaBackupString.DecodeRaw(Build(0, 0b11_00_10_01, 0b00_00_00_11));

        Assert.Equal(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["1970-01-01"] = 1,
                ["1970-01-02"] = 2,
                ["1970-01-04"] = 3,
                ["1970-01-05"] = 3,
            },
            raw.ToDictionary(StringComparer.Ordinal));
    }

    [Fact]
    public void Start_day_is_big_endian_over_three_bytes()
    {
        // 0x01_02_03 = 66051 日目 = 2150-11-04
        var records = PwaBackupString.Decode(Build(0x010203, 0b11));

        Assert.Equal(new KeyValuePair<string, RecordStatus>("2150-11-04", RecordStatus.Little), Assert.Single(records));
    }

    [Fact]
    public void Last_representable_day_is_accepted()
    {
        var records = PwaBackupString.Decode(Build(MaxDay, 0b01));

        Assert.Equal(new KeyValuePair<string, RecordStatus>("9999-12-31", RecordStatus.Done), Assert.Single(records));
    }

    [Fact]
    public void Start_day_after_last_representable_day_is_malformed()
    {
        AssertError(PwaBackupStringError.Malformed, Build(MaxDay + 1, 0b01));
        AssertError(PwaBackupStringError.Malformed, Build(MaxDay + 1)); // 記録がなくても開始日で不正
        AssertError(PwaBackupStringError.Malformed, Build(0xFFFFFF, 0));
    }

    [Fact]
    public void Record_after_last_representable_day_is_malformed()
    {
        AssertError(PwaBackupStringError.Malformed, Build(MaxDay, 0b01_00));
    }

    [Fact]
    public void Unrecorded_days_after_last_representable_day_are_allowed()
    {
        var records = PwaBackupString.Decode(Build(MaxDay, 0b01, 0));

        Assert.Equal(["9999-12-31"], records.Keys.ToArray());
    }

    // ---- エラーの形 ----

    [Fact]
    public void Error_messages_do_not_contain_the_input()
    {
        var inputs = new[] { "1AE1QAxw", "1AE1QAR+", "2AE1QARw", "1AA", "1" + new string('Q', 50_000) };
        foreach (var input in inputs)
        {
            var ex = Assert.Throws<PwaBackupStringException>(() => PwaBackupString.Decode(input));
            Assert.False(string.IsNullOrWhiteSpace(ex.Message));
            Assert.DoesNotContain("AE1Q", ex.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("QQQQ", ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Every_error_has_a_distinct_message()
    {
        var messages = Enum.GetValues<PwaBackupStringError>()
            .Select(e => new PwaBackupStringException(e).Message)
            .ToArray();

        Assert.Equal(5, messages.Length);
        Assert.Equal(messages.Length, messages.Distinct(StringComparer.Ordinal).Count());
    }

    // ---- ヘルパー ----

    private static void AssertError(PwaBackupStringError expected, string? input)
    {
        var ex = Assert.Throws<PwaBackupStringException>(() => PwaBackupString.DecodeRaw(input));
        Assert.Equal(expected, ex.Error);

        var ex2 = Assert.Throws<PwaBackupStringException>(() => PwaBackupString.Decode(input));
        Assert.Equal(expected, ex2.Error);
    }

    /// <summary>開始日と記録のバイト列から v1 の文字列を組み立てる（本体とは独立に CRC-8・base64url を実装）。</summary>
    private static string Build(int startDay, params byte[] data)
    {
        var body = new List<byte> { (byte)(startDay >> 16), (byte)(startDay >> 8), (byte)startDay };
        body.AddRange(data);
        body.Add(Crc8(body));
        return "1" + ToBase64Url(body.ToArray());
    }

    private static byte Crc8(IEnumerable<byte> bytes)
    {
        var c = 0;
        foreach (var b in bytes)
        {
            c ^= b;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 0x80) != 0 ? ((c << 1) ^ 0x07) & 0xFF : (c << 1) & 0xFF;
            }
        }
        return (byte)c;
    }

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
