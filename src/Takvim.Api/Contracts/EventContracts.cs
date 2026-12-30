using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Takvim.Api.Services;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Contracts;

/// <summary>
/// Tekrarlanan bir etkinlikte değişikliğin hangi tekrarlara uygulanacağı.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<RecurrenceScope>))]
public enum RecurrenceScope
{
    /// <summary>Serinin tamamı.</summary>
    All,

    /// <summary>Yalnızca seçilen tekrar.</summary>
    This,

    /// <summary>Seçilen tekrar ve sonrası.</summary>
    Following
}

/// <summary>
/// Etkinlik oluşturma ve güncelleme isteği.
/// Tüm zamanlar UTC olarak gönderilmelidir (ör. 2026-11-25T09:00:00Z).
/// </summary>
public class EventRequest : IValidatableObject
{
    private static readonly DateTime MinDate = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MaxDate = new(2200, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan MaxLength = TimeSpan.FromDays(366);

    [Required(ErrorMessage = "Başlık zorunludur.")]
    [StringLength(200, ErrorMessage = "Başlık en fazla 200 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Açıklama en fazla 2000 karakter olabilir.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Başlangıç zamanı zorunludur.")]
    public DateTime? StartAtUtc { get; set; }

    /// <summary>
    /// Bitiş hariç tutulur: tüm gün etkinliğinde son günün ertesi 00:00'ıdır.
    /// </summary>
    [Required(ErrorMessage = "Bitiş zamanı zorunludur.")]
    public DateTime? EndAtUtc { get; set; }

    public bool IsAllDay { get; set; }

    /// <summary>
    /// IANA saat dilimi. Boş bırakılırsa Europe/Istanbul kullanılır.
    /// </summary>
    public string? TimeZoneId { get; set; }

    [StringLength(250, ErrorMessage = "Konum en fazla 250 karakter olabilir.")]
    public string? Location { get; set; }

    /// <summary>
    /// Etkinliğe özel renk. Boşsa kategori rengi, o da yoksa takvim rengi geçerlidir.
    /// </summary>
    [RegularExpression(ColorFormat.Pattern, ErrorMessage = ColorFormat.Error)]
    public string? ColorHex { get; set; }

    /// <summary>
    /// Boş bırakılırsa yeni etkinlik varsayılan takvime eklenir,
    /// güncellenen etkinlik kendi takviminde kalır.
    /// </summary>
    public int? CalendarId { get; set; }

    public int? CategoryId { get; set; }

    /// <summary>
    /// Tekrar kuralı (RFC 5545 RRULE), ör. FREQ=WEEKLY;BYDAY=MO,WE;COUNT=10.
    /// Boşsa etkinlik tekrarlanmaz.
    /// </summary>
    [StringLength(200, ErrorMessage = "Tekrar kuralı en fazla 200 karakter olabilir.")]
    public string? RecurrenceRule { get; set; }

    /// <summary>
    /// Başlangıçtan kaç dakika önce hatırlatılacağı, ör. [10, 1440] (en fazla
    /// beş). Tüm gün etkinliklerinde 00.00'a göredir: -540 aynı gün 09.00'dır.
    /// Gönderilmezse güncellenen etkinliğin hatırlatıcıları değişmez.
    /// </summary>
    public List<int>? Reminders { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult(
                "Başlık boş olamaz.",
                [nameof(Title)]);
        }

        if (StartAtUtc < MinDate || EndAtUtc > MaxDate)
        {
            yield return new ValidationResult(
                "Tarih 1900 ile 2200 yılları arasında olmalıdır.",
                [nameof(StartAtUtc)]);
        }

        if (EndAtUtc < StartAtUtc)
        {
            yield return new ValidationResult(
                "Bitiş zamanı başlangıç zamanından önce olamaz.",
                [nameof(EndAtUtc)]);
        }

        if (EndAtUtc - StartAtUtc > MaxLength)
        {
            yield return new ValidationResult(
                "Etkinlik en fazla bir yıl sürebilir.",
                [nameof(EndAtUtc)]);
        }

        if (!string.IsNullOrEmpty(TimeZoneId) && !TimeZones.IsKnown(TimeZoneId))
        {
            yield return new ValidationResult(
                "Saat dilimi tanınmıyor.",
                [nameof(TimeZoneId)]);
        }

        if (!string.IsNullOrEmpty(RecurrenceRule) &&
            !Services.Recurrence.RecurrenceRule.TryParse(RecurrenceRule, out _, out var error))
        {
            yield return new ValidationResult(
                error,
                [nameof(RecurrenceRule)]);
        }

        if (FindReminderError() is { } reminderError)
        {
            yield return new ValidationResult(
                reminderError,
                [nameof(Reminders)]);
        }
    }

    private string? FindReminderError()
    {
        if (Reminders is null)
            return null;

        if (Reminders.Count > ReminderRules.MaxPerEvent)
            return $"Bir etkinliğe en fazla {ReminderRules.MaxPerEvent} hatırlatıcı eklenebilir.";

        if (Reminders.Distinct().Count() < Reminders.Count)
            return "Aynı zamana iki hatırlatıcı eklenemez.";

        return Reminders
            .Select(x => ReminderRules.FindError(x, IsAllDay))
            .FirstOrDefault(x => x is not null);
    }
}

/// <summary>
/// Etkinlik. Tarih aralığıyla listelenen serilerde her tekrar ayrı bir öğedir.
/// </summary>
public record EventResponse
{
    /// <summary>
    /// Kaydın kimliği. Bir serinin değiştirilmemiş tekrarlarında serinin kimliğidir.
    /// </summary>
    public required int Id { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public required DateTime StartAtUtc { get; init; }

    public required DateTime EndAtUtc { get; init; }

    public required bool IsAllDay { get; init; }

    /// <summary>Tüm gün etkinliğinin ilk günü; diğerlerinde boştur.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Tüm gün etkinliğinin bitişi (bu gün hariç); diğerlerinde boştur.</summary>
    public DateOnly? EndDate { get; init; }

    public required string TimeZoneId { get; init; }

    public string? Location { get; init; }

    /// <summary>Etkinliğe özel renk; seçilmemişse boştur.</summary>
    public string? ColorHex { get; init; }

    public required int CalendarId { get; init; }

    public required string CalendarName { get; init; }

    public required string CalendarColor { get; init; }

    public int? CategoryId { get; init; }

    public string? CategoryName { get; init; }

    public string? CategoryColor { get; init; }

    public string? RecurrenceRule { get; init; }

    /// <summary>Etkinlik bir serinin parçasıysa serinin kimliği.</summary>
    public int? SeriesId { get; init; }

    /// <summary>
    /// Tekrarın serideki asıl başlangıcı. Tek bir tekrarı güncellerken veya
    /// silerken "occurrence" parametresi olarak geri gönderilir.
    /// </summary>
    public DateTime? OccurrenceStartUtc { get; init; }

    /// <summary>Yakından uzağa doğru etkinliğin hatırlatıcıları.</summary>
    public required List<ReminderResponse> Reminders { get; init; }
}
