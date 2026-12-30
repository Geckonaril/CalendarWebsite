using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Services;

/// <summary>
/// Hatırlatıcıları yönetir ve hangi anlarda bildirim gösterileceğini
/// hesaplar. Bildirimi tarayıcı gösterir.
/// </summary>
public class ReminderService
{
    private const int DefaultRangeDays = 30;
    private const int MaxRangeDays = 92;

    private readonly AppDbContext _db;

    public ReminderService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// [from, to) aralığında gerçekleşecek hatırlatmalar, zaman sırasıyla.
    /// Gizlenen takvimlerdekiler de döner: takvimi gizlemek yalnızca
    /// görünümü değiştirir.
    /// </summary>
    public async Task<List<ReminderOccurrenceResponse>> ListAsync(
        int userId, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var (fromUtc, toUtc) = EventQueries.ReadRange(
            from, to, DefaultRangeDays, MaxRangeDays,
            "Hatırlatmalar tek istekte en fazla üç ay için listelenebilir.");

        // Hatırlatması aralığa düşebilecek en erken ve en geç başlangıç
        var firstStart = fromUtc.AddMinutes(ReminderRules.MinAllDayMinutes);
        var lastStart = toUtc.AddMinutes(ReminderRules.MaxMinutes);

        var events = await _db.Events
            .ReadableBy(userId)
            .Overlapping(firstStart, lastStart)
            .Where(e => e.Reminders.Any())
            .ToListAsync(ct);

        var finder = await OccurrenceFinder.LoadAsync(_db, events, ct);

        return events
            .SelectMany(ev => finder
                .Find(ev,
                    fromUtc.AddMinutes(ev.Reminders.Min(r => r.MinutesBefore)),
                    toUtc.AddMinutes(ev.Reminders.Max(r => r.MinutesBefore)))
                .SelectMany(x => ev.Reminders.Select(r => (
                    Reminder: r,
                    Occurrence: x,
                    RemindAt: x.StartUtc.AddMinutes(-r.MinutesBefore))))
                .Where(x => x.RemindAt >= fromUtc && x.RemindAt < toUtc)
                .Select(x => new ReminderOccurrenceResponse(
                    x.Reminder.Id,
                    x.Reminder.MinutesBefore,
                    x.Reminder.IsEnabled,
                    x.RemindAt,
                    ev.ToResponse(x.Occurrence))))
            .OrderBy(x => x.RemindAtUtc)
            .ThenBy(x => x.ReminderId)
            .ToList();
    }

    public async Task<List<ReminderResponse>> ListForEventAsync(
        int userId, int eventId, CancellationToken ct)
    {
        var ev = await FindEventAsync(userId, eventId, ct);

        return ev.Reminders
            .OrderBy(r => r.MinutesBefore)
            .Select(EventQueries.ToResponse)
            .ToList();
    }

    public async Task<ReminderResponse> GetAsync(int userId, int id, CancellationToken ct) =>
        (await FindAsync(userId, id, ct)).ToResponse();

    public async Task<ReminderResponse> CreateAsync(
        int userId, int eventId, ReminderRequest request, CancellationToken ct)
    {
        var ev = await FindEventAsync(userId, eventId, ct);

        if (ev.Reminders.Count >= ReminderRules.MaxPerEvent)
        {
            throw ApiException.Conflict(
                $"Bir etkinliğe en fazla {ReminderRules.MaxPerEvent} hatırlatıcı eklenebilir.");
        }

        var reminder = new Reminder();
        Apply(reminder, ev, request);

        ev.Reminders.Add(reminder);
        await _db.SaveChangesAsync(ct);

        return reminder.ToResponse();
    }

    public async Task<ReminderResponse> UpdateAsync(
        int userId, int id, ReminderRequest request, CancellationToken ct)
    {
        var reminder = await FindAsync(userId, id, ct);

        Apply(reminder, reminder.Event, request);
        await _db.SaveChangesAsync(ct);

        return reminder.ToResponse();
    }

    public async Task DeleteAsync(int userId, int id, CancellationToken ct)
    {
        _db.Reminders.Remove(await FindAsync(userId, id, ct));
        await _db.SaveChangesAsync(ct);
    }

    private static void Apply(Reminder reminder, CalendarEvent ev, ReminderRequest request)
    {
        var minutes = request.MinutesBefore!.Value;

        if (ReminderRules.FindError(minutes, ev.IsAllDay) is { } error)
            throw ApiException.Invalid(nameof(request.MinutesBefore), error);

        if (ev.Reminders.Any(r => r != reminder && r.MinutesBefore == minutes))
        {
            throw ApiException.Conflict(
                "Bu etkinlikte aynı zamana ayarlı bir hatırlatıcı zaten var.");
        }

        reminder.MinutesBefore = minutes;
        reminder.IsEnabled = request.IsEnabled;
    }

    private async Task<CalendarEvent> FindEventAsync(
        int userId, int eventId, CancellationToken ct) =>
        await _db.Events
            .Include(e => e.Reminders)
            .FirstOrDefaultAsync(e =>
                e.Id == eventId && e.Calendar.UserId == userId && !e.IsCancelled, ct)
        ?? throw ApiException.NotFound("Etkinlik bulunamadı.");

    private async Task<Reminder> FindAsync(int userId, int id, CancellationToken ct) =>
        await _db.Reminders
            .Include(r => r.Event.Reminders)
            .FirstOrDefaultAsync(r =>
                r.Id == id && r.Event.Calendar.UserId == userId && !r.Event.IsCancelled, ct)
        ?? throw ApiException.NotFound("Hatırlatıcı bulunamadı.");
}
