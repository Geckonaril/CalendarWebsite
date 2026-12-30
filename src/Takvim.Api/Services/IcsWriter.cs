using System.Globalization;
using System.Text;

namespace Takvim.Api.Services;

/// <summary>
/// iCalendar (RFC 5545) metni yazar: satır uzunluğu, özel karakterler ve
/// tarih biçimleri burada uygulanır.
/// </summary>
public sealed class IcsWriter
{
    // Satırlar UTF-8 olarak en fazla 75 bayttır; devamı boşlukla başlar
    private const int MaxLineBytes = 75;

    private readonly StringBuilder _text = new();

    public void Line(string line)
    {
        var used = 0;

        foreach (var rune in line.EnumerateRunes())
        {
            if (used + rune.Utf8SequenceLength > MaxLineBytes)
            {
                _text.Append("\r\n ");
                used = 1;
            }

            _text.Append(rune.ToString());
            used += rune.Utf8SequenceLength;
        }

        _text.Append("\r\n");
    }

    /// <summary>Kullanıcının yazdığı metin; boşsa satır yazılmaz.</summary>
    public void Text(string name, string? value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        Line(name + ":" + value
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .ReplaceLineEndings("\\n"));
    }

    public void Date(string name, DateOnly date) =>
        Line($"{name};VALUE=DATE:{Format(date, "yyyyMMdd")}");

    public void Utc(string name, DateTime utc) =>
        Line($"{name}:{FormatUtc(utc)}");

    /// <summary>
    /// Saat dilimiyle birlikte yerel zaman. Tekrarlanan etkinliklerde
    /// gereklidir: yaz saatine geçilince ders yine 09.00'da başlar.
    /// </summary>
    public void Local(string name, DateTime utc, string zoneId) =>
        Line($"{name};TZID={zoneId}:{FormatLocal(TimeZones.Get(zoneId).ToLocal(utc))}");

    /// <summary>
    /// Saat diliminin verilen aralıktaki kuralları. Her geçiş ayrı ayrı
    /// yazılır; dosyayı okuyan uygulamanın dilimi tanıması gerekmez.
    /// </summary>
    public void TimeZone(string zoneId, DateTime fromUtc, DateTime toUtc)
    {
        var zone = TimeZones.Get(zoneId);

        Line("BEGIN:VTIMEZONE");
        Line($"TZID:{zoneId}");

        var offset = zone.GetUtcOffset(fromUtc);
        Observance(zone, fromUtc, offset, offset);

        for (var day = fromUtc; day < toUtc; day = day.AddDays(1))
        {
            var next = zone.GetUtcOffset(day.AddDays(1));

            if (next == offset)
                continue;

            Observance(zone, FindTransition(zone, day, offset), offset, next);
            offset = next;
        }

        Line("END:VTIMEZONE");
    }

    /// <summary>Gün içinde saatin değiştiği an (dakika hassasiyetiyle).</summary>
    private static DateTime FindTransition(TimeZoneInfo zone, DateTime day, TimeSpan offset)
    {
        var (before, after) = (0, 24 * 60);

        while (after - before > 1)
        {
            var middle = (before + after) / 2;

            if (zone.GetUtcOffset(day.AddMinutes(middle)) == offset)
                before = middle;
            else
                after = middle;
        }

        return day.AddMinutes(after);
    }

    private void Observance(TimeZoneInfo zone, DateTime utc, TimeSpan from, TimeSpan to)
    {
        var kind = zone.IsDaylightSavingTime(utc) ? "DAYLIGHT" : "STANDARD";

        Line($"BEGIN:{kind}");
        Line($"DTSTART:{FormatLocal(utc + from)}");
        Line($"TZOFFSETFROM:{FormatOffset(from)}");
        Line($"TZOFFSETTO:{FormatOffset(to)}");
        Line($"END:{kind}");
    }

    public static string FormatUtc(DateTime utc) => FormatLocal(utc) + "Z";

    private static string FormatLocal(DateTime value) =>
        Format(value, "yyyyMMdd'T'HHmmss");

    private static string FormatOffset(TimeSpan offset) =>
        (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString("hhmm", CultureInfo.InvariantCulture);

    private static string Format(IFormattable value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);

    public byte[] ToBytes() => Encoding.UTF8.GetBytes(_text.ToString());
}
