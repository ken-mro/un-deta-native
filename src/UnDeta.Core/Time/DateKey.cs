using System.Globalization;

namespace UnDeta.Core.Time;

/// <summary>
/// 日付キー（<c>YYYY-MM-DD</c>）のユーティリティ。reference/pwa/src/lib/date.js と同じ振る舞い。
/// 日付は <see cref="DateOnly"/> で計算するため、夏時間や時刻の影響を受けない。
/// 例外メッセージには値（記録データ）を含めない。
/// </summary>
public static class DateKey
{
    private const int KeyLength = 10;

    /// <summary>日付を 'YYYY-MM-DD'（年は4桁ゼロ埋め）にする。</summary>
    public static string ToKey(DateOnly date) =>
        date.ToString("yyyy'-'MM'-'dd", CultureInfo.InvariantCulture);

    /// <summary>'YYYY-MM-DD' として正しく、かつ実在する日付か。</summary>
    public static bool IsValid(string? key) => TryParse(key, out _);

    /// <summary>日付キーを解析する。形式が違う・実在しない日付なら false。</summary>
    public static bool TryParse(string? key, out DateOnly date)
    {
        date = default;
        if (key is null || key.Length != KeyLength || key[4] != '-' || key[7] != '-')
        {
            return false;
        }

        if (!TryDigits(key, 0, 4, out var y) || !TryDigits(key, 5, 2, out var m) || !TryDigits(key, 8, 2, out var d))
        {
            return false;
        }

        if (y < 1 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m))
        {
            return false;
        }

        date = new DateOnly(y, m, d);
        return true;
    }

    /// <summary>日付キーを解析する。不正なら <see cref="FormatException"/>。</summary>
    public static DateOnly Parse(string key) =>
        TryParse(key, out var date) ? date : throw new FormatException("不正な日付キーです。");

    /// <summary>日付キーに n 日（負も可）を足す。範囲外なら <see cref="ArgumentOutOfRangeException"/>。</summary>
    public static string AddDays(string key, int days)
    {
        var dayNumber = (long)Parse(key).DayNumber + days;
        if (dayNumber < DateOnly.MinValue.DayNumber || dayNumber > DateOnly.MaxValue.DayNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(days), "日付の範囲を超えています。");
        }

        return ToKey(DateOnly.FromDayNumber((int)dayNumber));
    }

    /// <summary>b - a の日数。</summary>
    public static int DiffDays(string a, string b) => Parse(b).DayNumber - Parse(a).DayNumber;

    // ASCII の 0〜9 だけを数字として受け付ける（char.IsDigit や \d は全角・他の数字体系も通すため使わない）
    private static bool TryDigits(string s, int start, int length, out int value)
    {
        value = 0;
        for (var i = start; i < start + length; i++)
        {
            var c = s[i];
            if (c < '0' || c > '9')
            {
                return false;
            }

            value = (value * 10) + (c - '0');
        }

        return true;
    }
}
