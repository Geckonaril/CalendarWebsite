using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Services;

/// <summary>Etkinlik okuyan servislerin ortak sorguları ve dönüşümleri.</summary>
public static class EventQueries
{
    /// <summary>Kullanıcının etkinlikleri, yanıtta gereken ilişkileriyle.</summary>
    public static IQueryable<CalendarEvent> ReadableBy(
        this IQueryable<CalendarEvent> events, int userId) =>
        events
            .AsNoTracking()
            .Include(e => e.Calendar)
            .Include(e => e.Category)
            .Include(e => e.Series)
            .Include(e => e.Reminders)
            .OwnedBy(userId);

    public static IQueryable<CalendarEvent> OwnedBy(
        this IQueryable<CalendarEvent> events, int userId) =>
        events.Where(e => e.Calendar.UserId == userId && !e.IsCancelled);

    /// <summary>
    /// [from, to) aralığıyla kesişebilecek kayıtlar. Bitiş hariç tutulur:
    /// 10.00'da biten etkinlik 10.00'da başlayan aralıkta görünmez.
    /// Süresiz etkinlikler başlangıçlarına göre alınır.
    /// </summary>
    public static IQueryable<CalendarEvent> Overlapping(
        this IQueryable<CalendarEvent> events, DateTime from, DateTime to) =>
        events.Where(e => e.StartAtUtc < to && (e.RecurrenceRule == null
            ? e.EndAtUtc > from || e.StartAtUtc >= from
            : e.RecurrenceEndUtc == null || e.RecurrenceEndUtc >= from));

    public static EventResponse ToResponse(this CalendarEvent ev, Occurrence? occurrence = null)
    {
        var start = occurrence?.StartUtc ?? ev.StartAtUtc;
        var end = occurrence?.EndUtc ?? ev.EndAtUtc;
        var zone = TimeZones.Get(ev.TimeZoneId);
        var isSeries = ev.RecurrenceRule is not null;

        return new EventResponse
        {
            Id = ev.Id,
            Title = ev.Title,
            Description = ev.Description,
            StartAtUtc = start,
            EndAtUtc = end,
            IsAllDay = ev.IsAllDay,
            StartDate = ev.IsAllDay ? zone.ToLocalDate(start) : null,
            EndDate = ev.IsAllDay ? zone.ToLocalDate(end) : null,
            TimeZoneId = ev.TimeZoneId,
            Location = ev.Location,
            ColorHex = ev.ColorHex,
            CalendarId = ev.CalendarId,
            CalendarName = ev.Calendar.Name,
            CalendarColor = ev.Calendar.ColorHex,
            CategoryId = ev.CategoryId,
            CategoryName = ev.Category?.Name,
            CategoryColor = ev.Category?.ColorHex,
            RecurrenceRule = ev.RecurrenceRule ?? ev.Series?.RecurrenceRule,
            SeriesId = isSeries ? ev.Id : ev.SeriesId,
            OccurrenceStartUtc = isSeries ? start : ev.OriginalStartUtc,
            Reminders = ev.Reminders
                .OrderBy(r => r.MinutesBefore)
                .Select(ToResponse)
                .ToList()
        };
    }

    public static ReminderResponse ToResponse(this Reminder reminder) =>
        new(reminder.Id, reminder.EventId, reminder.MinutesBefore, reminder.IsEnabled);

    /// <summary>
    /// İstekteki aralığı doğrular ve UTC'ye çevirir. Verilmeyen uç diğerine
    /// göre, ikisi de yoksa şu andan başlayarak tamamlanır.
    /// </summary>
    public static (DateTime From, DateTime To) ReadRange(
        DateTime? from, DateTime? to, int defaultDays, int maxDays, string tooLongMessage)
    {
        if (from?.Year is < 1901 or > 2200 || to?.Year is < 1901 or > 2200)
        {
            throw ApiException.Invalid(
                nameof(from), "Tarih 1901 ile 2200 yılları arasında olmalıdır.");
        }

        var start = ToUtc(from ?? to?.AddDays(-defaultDays) ?? DateTime.UtcNow);
        var end = to is null ? start.AddDays(defaultDays) : ToUtc(to.Value);

        if (end <= start)
        {
            throw ApiException.Invalid(
                nameof(to), "Bitiş tarihi başlangıç tarihinden sonra olmalıdır.");
        }

        return (end - start).TotalDays <= maxDays
            ? (start, end)
            : throw ApiException.Invalid(nameof(to), tooLongMessage);
    }

    /// <summary>UTC'ye çevirir ve saniyenin altını atar.</summary>
    public static DateTime ToUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);

        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerSecond));
    }
}
