using System.ComponentModel.DataAnnotations;

namespace Takvim.Api.Contracts;

/// <summary>Hatırlatıcı oluşturma ve güncelleme isteği.</summary>
public class ReminderRequest
{
    /// <summary>
    /// Başlangıçtan kaç dakika önce hatırlatılacağı. Tüm gün etkinliklerinde
    /// 00.00'a göredir; eksi değer aynı günün içini gösterir
    /// (-540 = aynı gün 09.00, 900 = bir gün önce 09.00).
    /// </summary>
    [Required(ErrorMessage = "Hatırlatma zamanı zorunludur.")]
    public int? MinutesBefore { get; set; }

    /// <summary>false ise hatırlatıcı saklanır ama bildirim üretmez.</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>Etkinliğe ait hatırlatıcı.</summary>
public record ReminderResponse(
    int Id,
    int EventId,
    int MinutesBefore,
    bool IsEnabled
);

/// <summary>
/// Hatırlatıcının gerçekleşeceği tek bir an. Tekrarlanan etkinliklerde
/// her tekrar için ayrı bir öğe döner.
/// </summary>
/// <param name="ReminderId">Hatırlatıcının kimliği.</param>
/// <param name="MinutesBefore">Başlangıçtan kaç dakika önce olduğu.</param>
/// <param name="IsEnabled">Kapalıysa bildirim gösterilmemelidir.</param>
/// <param name="RemindAtUtc">Hatırlatmanın kesin zamanı.</param>
/// <param name="Event">Hatırlatılan etkinlik (serilerde ilgili tekrar).</param>
public record ReminderOccurrenceResponse(
    int ReminderId,
    int MinutesBefore,
    bool IsEnabled,
    DateTime RemindAtUtc,
    EventResponse Event
);
