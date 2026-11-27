using System.Globalization;
using UnDeta.Core.Records;
using UnDeta.Core.Time;

namespace UnDeta.Core.Backup;

/// <summary>
/// PWA 版の「バックアップ」でコピーした文字列（形式 v1）のデコード。reference/pwa/src/lib/backup-codec.js の
/// <c>decodeBackup</c> の移植で、互換性は reference/pwa/backup-string-vectors.json で固定している。
/// <para>
/// 形式 v1: 先頭1文字 = 版 '1'、続けて base64url（パディングなし）で
/// [開始日: 1970-01-01 からの日数 3バイト BE][記録: 1日2bit（0=未記録, 1=出た, 2=旧「出てない」, 3=ちょっと出た）、
/// 1バイトに4日、下位ビットから][CRC-8（多項式 0x07）: 上記バイト列に対して 1バイト]。空データは '1' のみ。
/// </para>
/// 入力は信頼できないものとして扱い、長さを先に制限する。例外メッセージには入力・記録データを含めない。
/// </summary>
public static class PwaBackupString
{
    /// <summary>対応している形式の版。</summary>
    public const char FormatVersion = '1';

    /// <summary>空白を除いた文字列の上限（約 200 年分）。空白込みではこの2倍まで。</summary>
    public const int MaxInputLength = 50_000;

    private const int MaxDay = 2_932_896; // 1970-01-01 から 9999-12-31（日付キーで表せる最終日）までの日数

    private static readonly int EpochDayNumber = new DateOnly(1970, 1, 1).DayNumber;

    /// <summary>
    /// 文字列を記録にする。旧値 2（「出てない」）は未記録として捨て、「出た」「ちょっと出た」だけを日付順・読み取り専用で返す。
    /// 読み込み後の流れ（上書き／統合／衝突の確認）は ZIP の復元と同じく、この結果を渡して行う。
    /// 不正なら <see cref="PwaBackupStringException"/>。
    /// </summary>
    public static IReadOnlyDictionary<string, RecordStatus> Decode(string? input)
    {
        var raw = DecodeRaw(input);
        var records = new SortedDictionary<string, RecordStatus>(StringComparer.Ordinal);
        foreach (var (date, value) in raw)
        {
            // DecodeRaw の値は 1〜3 だけ。2 は None になる
            if (RecordStatuses.TryNormalize(value, out var status) && RecordStatuses.IsRecorded(status))
            {
                records.Add(date, status);
            }
        }
        return records.AsReadOnly();
    }

    /// <summary>
    /// 文字列を生の値（1 / 2 / 3）のまま記録にする（日付順・読み取り専用）。JS の <c>decodeBackup</c> の戻り値と同じ。
    /// 不正なら <see cref="PwaBackupStringException"/>。
    /// </summary>
    public static IReadOnlyDictionary<string, int> DecodeRaw(string? input)
    {
        if (input is null)
        {
            throw new PwaBackupStringException(PwaBackupStringError.Empty);
        }
        if (input.Length > MaxInputLength * 2)
        {
            throw new PwaBackupStringException(PwaBackupStringError.TooLong);
        }

        var s = RemoveWhitespace(input);
        if (s.Length == 0)
        {
            throw new PwaBackupStringException(PwaBackupStringError.Empty);
        }
        if (s.Length > MaxInputLength)
        {
            throw new PwaBackupStringException(PwaBackupStringError.TooLong);
        }
        foreach (var c in s)
        {
            if (Base64UrlValue(c) < 0)
            {
                throw new PwaBackupStringException(PwaBackupStringError.Malformed);
            }
        }
        if (s[0] != FormatVersion)
        {
            throw new PwaBackupStringException(PwaBackupStringError.UnknownVersion);
        }

        var records = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (s.Length == 1)
        {
            return records.AsReadOnly();
        }

        var bytes = FromBase64Url(s.AsSpan(1));
        if (bytes is null || bytes.Length < 4)
        {
            throw new PwaBackupStringException(PwaBackupStringError.Malformed);
        }

        var body = bytes.AsSpan(0, bytes.Length - 1);
        if (Crc8(body) != bytes[^1])
        {
            throw new PwaBackupStringException(PwaBackupStringError.Checksum);
        }

        var startDay = (body[0] << 16) | (body[1] << 8) | body[2];
        if (startDay > MaxDay)
        {
            throw new PwaBackupStringException(PwaBackupStringError.Malformed);
        }

        for (var i = 3; i < body.Length; i++)
        {
            for (var k = 0; k < 4; k++)
            {
                var value = (body[i] >> (k * 2)) & 3;
                if (value == 0)
                {
                    continue;
                }

                var day = startDay + ((i - 3) * 4) + k;
                if (day > MaxDay)
                {
                    throw new PwaBackupStringException(PwaBackupStringError.Malformed);
                }

                records.Add(DateKey.ToKey(DateOnly.FromDayNumber(EpochDayNumber + day)), value);
            }
        }

        return records.AsReadOnly();
    }

    /// <summary>JS の <c>input.replace(/\s+/g, '')</c> と同じ文字（WhiteSpace と LineTerminator）を取り除く。</summary>
    private static string RemoveWhitespace(string input)
    {
        var sb = new System.Text.StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (!IsJsWhitespace(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    // .NET の char.IsWhiteSpace / Regex の \s は U+0085 を含み U+FEFF を含まないなど、JS の \s と違うため自前で判定する
    private static bool IsJsWhitespace(char c) =>
        c is '\t' or '\n' or '\v' or '\f' or '\r' or '\u2028' or '\u2029' or '\uFEFF'
        || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator;

    /// <summary>base64url の文字の値（0〜63）。それ以外の文字は -1（全角や他の文字体系は受け付けない）。</summary>
    private static int Base64UrlValue(char c) => c switch
    {
        >= 'A' and <= 'Z' => c - 'A',
        >= 'a' and <= 'z' => c - 'a' + 26,
        >= '0' and <= '9' => c - '0' + 52,
        '-' => 62,
        '_' => 63,
        _ => -1,
    };

    /// <summary>base64url（パディングなし）→ バイト列。長さの余りが 1 なら null。末尾の余りビットは無視する。</summary>
    private static byte[]? FromBase64Url(ReadOnlySpan<char> s)
    {
        if (s.Length % 4 == 1)
        {
            return null;
        }

        var bytes = new byte[s.Length * 6 / 8];
        var count = 0;
        var buffer = 0;
        var bits = 0;
        foreach (var c in s)
        {
            buffer = ((buffer << 6) | Base64UrlValue(c)) & 0xFFFF;
            bits += 6;
            if (bits >= 8)
            {
                bits -= 8;
                bytes[count++] = (byte)(buffer >> bits);
            }
        }
        return bytes;
    }

    private static byte Crc8(ReadOnlySpan<byte> bytes)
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
}
