using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>Hatırlatıcı zamanlarına ait kurallar.</summary>
public static class ReminderRules
{
    public const int MaxPerEvent = 5;

    /// <summary>En erken dört hafta önce.</summary>
    public const int MaxMinutes = 28 * MinutesPerDay;

    /// <summary>Tüm gün etkinliğinde en geç aynı gün 23.59.</summary>
    public const int MinAllDayMinutes = -(MinutesPerDay - 1);

    private const int MinutesPerDay = 24 * 60;

    /// <summary>Tüm gün etkinliklerinde hatırlatmanın varsayılan saati (09.00).</summary>
    private const int AllDayTime = 9 * 60;

    /// <summary>Zaman geçersizse mesajını, değilse null döndürür.</summary>
    public static string? FindError(int minutes, bool isAllDay)
    {
        if (minutes > MaxMinutes)
            return "Hatırlatma en fazla 4 hafta önce olabilir.";

        if (!isAllDay && minutes < 0)
            return "Hatırlatma, etkinliğin başlangıcından sonra olamaz.";

        return minutes < MinAllDayMinutes
            ? "Hatırlatma, etkinliğin ilk gününden sonra olamaz."
            : null;
    }

    /// <summary>
    /// Saatli etkinlik tüm güne (veya tersi) çevrildiğinde hatırlatıcının en
    /// yakın karşılığı: "1 saat önce" aynı gün 09.00, "1 gün önce" bir gün
    /// önce 09.00 olur.
    /// </summary>
    public static int Convert(int minutes, bool toAllDay)
    {
        if (toAllDay)
            return minutes / MinutesPerDay * MinutesPerDay - AllDayTime;

        var days = (minutes + MinutesPerDay - 1) / MinutesPerDay;
        return Math.Max(0, days) * MinutesPerDay;
    }

    /// <summary>
    /// Etkinliğin hatırlatıcılarını verilen zamanlara eşitler. Kalan
    /// hatırlatıcıların açık/kapalı durumu değişmez.
    /// </summary>
    public static void Set(CalendarEvent ev, IReadOnlyCollection<int> minutes)
    {
        ev.Reminders.RemoveAll(r => !minutes.Contains(r.MinutesBefore));

        ev.Reminders.AddRange(minutes
            .Except(ev.Reminders.Select(r => r.MinutesBefore))
            .ToList()
            .ConvertAll(x => new Reminder { MinutesBefore = x }));
    }

    public static List<Reminder> Copy(CalendarEvent ev) =>
        ev.Reminders.ConvertAll(r => new Reminder
        {
            MinutesBefore = r.MinutesBefore,
            IsEnabled = r.IsEnabled
        });
}
