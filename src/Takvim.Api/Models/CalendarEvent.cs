namespace Takvim.Api.Models;

/// <summary>
/// Takvim etkinliği. Üç farklı rolde bulunabilir:
/// <list type="bullet">
/// <item>Tekil etkinlik: RecurrenceRule ve SeriesId boştur.</item>
/// <item>Seri: RecurrenceRule doludur, tekrarlar okuma sırasında hesaplanır.</item>
/// <item>Seri istisnası: SeriesId doludur; serinin OriginalStartUtc anındaki
/// tek bir tekrarının yerine geçer veya (IsCancelled) onu iptal eder.</item>
/// </list>
/// </summary>
public class CalendarEvent
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime StartAtUtc { get; set; }

    public DateTime EndAtUtc { get; set; }

    public bool IsAllDay { get; set; }

    /// <summary>
    /// Etkinliğin saat dilimi (IANA). Tekrarların yerel saatini ve
    /// tüm gün etkinliklerinin hangi güne ait olduğunu belirler.
    /// </summary>
    public string TimeZoneId { get; set; } = "Europe/Istanbul";

    public string? Location { get; set; }

    /// <summary>Boşsa kategori rengi, o da yoksa takvim rengi kullanılır.</summary>
    public string? ColorHex { get; set; }

    public int CalendarId { get; set; }

    public Calendar Calendar { get; set; } = null!;

    public int? CategoryId { get; set; }

    public Category? Category { get; set; }

    // Tekrarlanan etkinlikler

    /// <summary>RFC 5545 RRULE metni, ör. FREQ=WEEKLY;BYDAY=MO,WE.</summary>
    public string? RecurrenceRule { get; set; }

    /// <summary>Son tekrarın bitişi; süresiz serilerde boştur.</summary>
    public DateTime? RecurrenceEndUtc { get; set; }

    public int? SeriesId { get; set; }

    public CalendarEvent? Series { get; set; }

    public List<CalendarEvent> Overrides { get; set; } = [];

    public DateTime? OriginalStartUtc { get; set; }

    public bool IsCancelled { get; set; }

    public List<Reminder> Reminders { get; set; } = [];
}
