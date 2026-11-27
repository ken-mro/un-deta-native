using System.Globalization;
using UnDeta.Core.Time;

namespace UnDeta.Core.Calendar;

/// <summary>
/// 月キー（<c>YYYY-MM</c>）のユーティリティ。reference/pwa/src/lib/month-calendar.js の
/// isValidMonthKey / monthOf / addMonths と同じ振る舞い（年は <see cref="DateOnly"/> で表せる 1〜9999）。
/// 例外メッセージには値（記録データ）を含めない。
/// </summary>
public static class MonthKey
{
    private const int KeyLength = 7;
    private const int MinYear = 1;
    private const int MaxYear = 9999;

    /// <summary>'YYYY-MM' として正しいか。</summary>
    public static bool IsValid(string? key) => TryParse(key, out _, out _);

    /// <summary>月キーを解析する。数字は ASCII の 0〜9 のみ。</summary>
    public static bool TryParse(string? key, out int year, out int month)
    {
        year = 0;
        month = 0;
        if (key is null || key.Length != KeyLength || key[4] != '-')
        {
            return false;
        }

        var y = 0;
        var m = 0;
        for (var i = 0; i < KeyLength; i++)
        {
            if (i == 4)
            {
                continue;
            }

            var c = key[i];
            if (c < '0' || c > '9')
            {
                return false;
            }

            if (i < 4)
            {
                y = (y * 10) + (c - '0');
            }
            else
            {
                m = (m * 10) + (c - '0');
            }
        }

        if (y < MinYear || m < 1 || m > 12)
        {
            return false;
        }

        year = y;
        month = m;
        return true;
    }

    /// <summary>年・月から 'YYYY-MM' を作る。範囲外なら <see cref="ArgumentOutOfRangeException"/>。</summary>
    public static string ToKey(int year, int month)
    {
        EnsureRange(year, month);
        return string.Create(CultureInfo.InvariantCulture, $"{year:D4}-{month:D2}");
    }

    /// <summary>日付キー → 月キー。不正な日付キーなら <see cref="FormatException"/>。</summary>
    public static string Of(string dateKey) => Of(DateKey.Parse(dateKey));

    /// <summary>日付 → 月キー。</summary>
    public static string Of(DateOnly date) => ToKey(date.Year, date.Month);

    /// <summary>その月の1日。不正な月キーなら <see cref="FormatException"/>。</summary>
    public static DateOnly FirstDay(string monthKey)
    {
        var (year, month) = Parse(monthKey);
        return new DateOnly(year, month, 1);
    }

    /// <summary>
    /// 月キーに n か月（負も可）を足す。不正な月キーなら <see cref="FormatException"/>、
    /// 結果が 0001-01〜9999-12 の外なら <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static string AddMonths(string monthKey, int months)
    {
        var (year, month) = Parse(monthKey);
        var total = ((long)year * 12) + (month - 1) + months;
        if (total < MinYear * 12L || total > (MaxYear * 12L) + 11)
        {
            throw new ArgumentOutOfRangeException(nameof(months), "月の範囲を超えています。");
        }

        return ToKey((int)(total / 12), (int)(total % 12) + 1);
    }

    internal static (int Year, int Month) Parse(string monthKey) =>
        TryParse(monthKey, out var year, out var month)
            ? (year, month)
            : throw new FormatException("不正な月キーです。");

    internal static void EnsureRange(int year, int month)
    {
        if (year < MinYear || year > MaxYear)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "年の範囲を超えています。");
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), "月の範囲を超えています。");
        }
    }
}
