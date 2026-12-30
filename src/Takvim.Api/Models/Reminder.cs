namespace Takvim.Api.Models;

/// <summary>
/// Etkinliğin hatırlatıcısı. Zaman, etkinliğin başlangıcına göre tutulur;
/// böylece serinin her tekrarında geçerlidir ve etkinlik taşınınca da
/// kendiliğinden doğru kalır.
/// </summary>
public class Reminder
{
    public int Id { get; set; }

    public int EventId { get; set; }

    public CalendarEvent Event { get; set; } = null!;

    /// <summary>
    /// Başlangıçtan kaç dakika önce hatırlatılacağı. Tüm gün etkinliklerinde
    /// gün başlangıcına (00.00) göredir; eksi değer aynı günün içini
    /// gösterir (-540 = aynı gün 09.00).
    /// </summary>
    public int MinutesBefore { get; set; }

    /// <summary>Kapatılan hatırlatıcı silinmez, yalnızca bildirim üretmez.</summary>
    public bool IsEnabled { get; set; } = true;
}
