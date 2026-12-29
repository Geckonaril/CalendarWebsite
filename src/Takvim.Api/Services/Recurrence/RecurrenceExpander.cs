using Takvim.Api.Models;

namespace Takvim.Api.Services.Recurrence;

public readonly record struct Occurrence(DateTime StartUtc, DateTime EndUtc);

/// <summary>
/// Bir serinin tekrarlarını hesaplar. Günler serinin saat diliminde
/// ilerletilir; böylece yaz saati uygulanan yerlerde de
/// "her gün 09.00" etkinliği hep yerel 09.00'da kalır.
/// </summary>
public static class RecurrenceExpander
{
    /// <summary>Süresiz seriler için hesaplamanın üst sınırı.</summary>
    public static readonly DateOnly MaxDate = new(2200, 12, 31);

    /// <summary>[fromUtc, toUtc) aralığıyla kesişen tekrarlar.</summary>
    public static IEnumerable<Occurrence> Expand(
        CalendarEvent series, DateTime fromUtc, DateTime toUtc)
    {
        var zone = TimeZones.Get(series.TimeZoneId);
        var length = series.EndAtUtc - series.StartAtUtc;

        // Saat dilimi farkları yüzünden sınırdaki günler kaçmasın diye
        // aralık birer gün genişletilir, kesişim aşağıda UTC ile denetlenir.
        var from = zone.ToLocalDate(fromUtc - length).AddDays(-1);
        var to = zone.ToLocalDate(toUtc).AddDays(1);

        foreach (var date in GetDates(series, zone, from, to))
        {
            var occurrence = At(series, zone, date);

            if (occurrence.StartUtc < toUtc &&
                (occurrence.EndUtc > fromUtc || occurrence.StartUtc >= fromUtc))
            {
                yield return occurrence;
            }
        }
    }

    public static bool IsOccurrence(CalendarEvent series, DateTime startUtc) =>
        Expand(series, startUtc, startUtc.AddTicks(1))
            .Any(x => x.StartUtc == startUtc);

    /// <summary>Verilen andan önce başlayan tekrar sayısı.</summary>
    public static int CountBefore(CalendarEvent series, DateTime startUtc) =>
        Expand(series, series.StartAtUtc, startUtc)
            .Count(x => x.StartUtc < startUtc);

    /// <summary>Son tekrarın bitişi; süresiz serilerde null.</summary>
    public static DateTime? GetSeriesEnd(CalendarEvent series)
    {
        if (!RecurrenceRule.Parse(series.RecurrenceRule!).IsFinite)
            return null;

        var zone = TimeZones.Get(series.TimeZoneId);
        var start = zone.ToLocalDate(series.StartAtUtc);
        var last = GetDates(series, zone, start, MaxDate).LastOrDefault(start);

        return At(series, zone, last).EndUtc;
    }

    private static IEnumerable<DateOnly> GetDates(
        CalendarEvent series, TimeZoneInfo zone, DateOnly from, DateOnly to) =>
        RecurrenceRule.Parse(series.RecurrenceRule!)
            .GetDates(zone.ToLocalDate(series.StartAtUtc), from, to);

    private static Occurrence At(
        CalendarEvent series, TimeZoneInfo zone, DateOnly date)
    {
        if (series.IsAllDay)
        {
            var days = zone.ToLocalDate(series.EndAtUtc).DayNumber -
                zone.ToLocalDate(series.StartAtUtc).DayNumber;

            return new Occurrence(
                zone.ToUtc(date.ToDateTime(TimeOnly.MinValue)),
                zone.ToUtc(date.AddDays(days).ToDateTime(TimeOnly.MinValue)));
        }

        var time = TimeOnly.FromDateTime(zone.ToLocal(series.StartAtUtc));
        var start = zone.ToUtc(date.ToDateTime(time));

        return new Occurrence(start, start + (series.EndAtUtc - series.StartAtUtc));
    }
}
