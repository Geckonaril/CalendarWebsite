using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Services;

/// <summary>Kullanıcının etkinliklerinde arama ve filtreleme.</summary>
public class EventSearchService
{
    private static readonly DateTime MinDate = new(1901, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MaxDate = new(2200, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db;

    public EventSearchService(AppDbContext db)
    {
        _db = db;
    }

    private sealed record Match(CalendarEvent Event, Occurrence Occurrence);

    /// <summary>
    /// Metin ve filtreler veritabanında uygulanır; tekrar kuralları SQL ile
    /// ifade edilemediği için serilerin en yakın tekrarı burada hesaplanır.
    /// Bunun için eşleşen kayıtların yalnızca zaman alanları okunur, ayrıntılar
    /// istenen sayfadakiler için ayrıca alınır.
    /// </summary>
    public async Task<EventSearchResponse> SearchAsync(
        int userId, EventSearchRequest request, CancellationToken ct)
    {
        var (from, to) = EventQueries.ReadRange(
            request.From ?? MinDate, request.To ?? MaxDate,
            defaultDays: 0, maxDays: int.MaxValue, tooLongMessage: "");

        var events = await Filter(
                _db.Events.OwnedBy(userId).Overlapping(from, to), request)
            .Select(e => new CalendarEvent
            {
                Id = e.Id,
                StartAtUtc = e.StartAtUtc,
                EndAtUtc = e.EndAtUtc,
                IsAllDay = e.IsAllDay,
                TimeZoneId = e.TimeZoneId,
                RecurrenceRule = e.RecurrenceRule,
                SeriesId = e.SeriesId
            })
            .ToListAsync(ct);

        var finder = await OccurrenceFinder.LoadAsync(_db, events, ct);
        var now = DateTime.UtcNow;

        // Bir seri ve değiştirilmiş tekrarları sonuçlarda tek satırdır
        var groups = events.GroupBy(e => e.SeriesId ?? e.Id).ToList();

        var upcoming = FindMatches(groups, e =>
                finder.FindFirst(e, now > from ? now : from, to))
            .Select(x => x.MinBy(m => m.Occurrence.StartUtc)!)
            .OrderBy(m => m.Occurrence.StartUtc)
            .ThenBy(m => m.Event.Id)
            .ToList();

        var past = FindMatches(groups, e => finder.FindLastEnded(e, from, to, now))
            .Select(x => x.MaxBy(m => m.Occurrence.StartUtc)!)
            .OrderByDescending(m => m.Occurrence.StartUtc)
            .ThenByDescending(m => m.Event.Id)
            .ToList();

        var page = (request.Period == EventPeriod.Past ? past : upcoming)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var ids = page.ConvertAll(m => m.Event.Id);
        var details = await _db.Events
            .ReadableBy(userId)
            .Where(e => ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);

        return new EventSearchResponse(
            // İki sorgu arasında silinen kayıt atlanır
            page.Where(m => details.ContainsKey(m.Event.Id))
                .Select(m => details[m.Event.Id].ToResponse(m.Occurrence))
                .ToList(),
            request.Page,
            request.PageSize,
            upcoming.Count,
            past.Count);
    }

    private static IQueryable<CalendarEvent> Filter(
        IQueryable<CalendarEvent> events, EventSearchRequest request)
    {
        if (request.CalendarId.Count > 0)
            events = events.Where(e => request.CalendarId.Contains(e.CalendarId));

        if (request.CategoryId.Count > 0)
        {
            events = events.Where(e =>
                e.CategoryId != null && request.CategoryId.Contains(e.CategoryId.Value));
        }

        if (request.HasReminder)
            events = events.Where(e => e.Reminders.Any(r => r.IsEnabled));

        if (request.IsRecurring)
            events = events.Where(e => e.RecurrenceRule != null || e.SeriesId != null);

        // Kelimelerin hepsi geçmelidir; hangi alanda ve hangi sırada olduğu önemli değildir
        foreach (var word in SearchText.Fold(request.Q ?? "").Split(
            (char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            events = events.Where(e =>
                SearchText.Translate(e.Title, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word) ||
                SearchText.Translate(e.Location, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word) ||
                SearchText.Translate(e.Description, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word) ||
                SearchText.Translate(e.Category!.Name, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word));
        }

        return events;
    }

    private static IEnumerable<List<Match>> FindMatches(
        IEnumerable<IEnumerable<CalendarEvent>> groups, Func<CalendarEvent, Occurrence?> find) =>
        groups
            .Select(group => group
                .Select(e => find(e) is { } occurrence ? new Match(e, occurrence) : null)
                .OfType<Match>()
                .ToList())
            .Where(matches => matches.Count > 0);
}
