using Takvim.Api.Contracts;

namespace Takvim.Api.Services;

/// <summary>
/// Türkiye'deki resmî tatiller (2429 sayılı Kanun). Harici API kullanılmaz;
/// ulusal günler sabittir, dinî bayramlar Diyanet takviminden alınmıştır.
/// </summary>
public static class TurkishHolidays
{
    private static readonly (int Month, int Day, string Name, bool IsHalfDay)[] NationalDays =
    [
        (1, 1, "Yılbaşı", false),
        (4, 23, "Ulusal Egemenlik ve Çocuk Bayramı", false),
        (5, 1, "Emek ve Dayanışma Günü", false),
        (5, 19, "Atatürk'ü Anma, Gençlik ve Spor Bayramı", false),
        (7, 15, "Demokrasi ve Millî Birlik Günü", false),
        (8, 30, "Zafer Bayramı", false),
        (10, 28, "Cumhuriyet Bayramı Arifesi", true),
        (10, 29, "Cumhuriyet Bayramı", false)
    ];

    // Bayramların 1. günleri. Kaynak: Diyanet İşleri Başkanlığı dinî günler
    // takvimi (vakithesaplama.diyanet.gov.tr). Listede olmayan yıllar için
    // yalnızca ulusal günler döner; takvim açıklandıkça buraya eklenmelidir.
    private static readonly (DateOnly Ramadan, DateOnly Sacrifice)[] ReligiousDays =
    [
        (new(2024, 4, 10), new(2024, 6, 16)),
        (new(2025, 3, 30), new(2025, 6, 6)),
        (new(2026, 3, 20), new(2026, 5, 27)),
        (new(2027, 3, 9), new(2027, 5, 16)),
        (new(2028, 2, 26), new(2028, 5, 5)),
        (new(2029, 2, 14), new(2029, 4, 24)),
        (new(2030, 2, 4), new(2030, 4, 13))
    ];

    /// <summary>[from, to) aralığındaki tatiller, tarih sırasıyla.</summary>
    public static List<HolidayResponse> GetBetween(DateOnly from, DateOnly to)
    {
        var national = Enumerable
            .Range(from.Year, to.Year - from.Year + 1)
            .SelectMany(year => NationalDays.Select(d =>
                new HolidayResponse(new DateOnly(year, d.Month, d.Day), d.Name, d.IsHalfDay)));

        var religious = ReligiousDays.SelectMany(x =>
            GetReligiousHoliday("Ramazan Bayramı", x.Ramadan, 3)
                .Concat(GetReligiousHoliday("Kurban Bayramı", x.Sacrifice, 4)));

        return national.Concat(religious)
            .Where(h => h.Date >= from && h.Date < to)
            .OrderBy(h => h.Date)
            .ToList();
    }

    private static IEnumerable<HolidayResponse> GetReligiousHoliday(
        string name, DateOnly firstDay, int days)
    {
        yield return new HolidayResponse(firstDay.AddDays(-1), $"{name} Arifesi", true);

        for (var i = 0; i < days; i++)
            yield return new HolidayResponse(firstDay.AddDays(i), $"{name} {i + 1}. Gün", false);
    }
}
