using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Services;

/// <summary>
/// Kullanıcının etkinliklerini yönetir. Seriler tek kayıt olarak saklanır;
/// tekrarları listeleme sırasında hesaplanır, tek bir tekrara yapılan
/// değişiklikler ise seriye bağlı istisna kayıtlarında tutulur.
/// </summary>
public class EventService
{
    private const int MaxRangeDays = 1100;

    private readonly AppDbContext _db;
    private readonly CalendarService _calendars;

    public EventService(AppDbContext db, CalendarService calendars)
    {
        _db = db;
        _calendars = calendars;
    }

    // ---------------------------------------------------------------
    // Okuma
    // ---------------------------------------------------------------

    /// <summary>
    /// Aralık verilirse onunla kesişen etkinlikleri, serilerin tekrarlarını
    /// tek tek açarak döndürür. Aralık yoksa kayıtlar olduğu gibi döner.
    /// </summary>
    public async Task<List<EventResponse>> ListAsync(
        int userId, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var events = _db.Events.ReadableBy(userId);

        if (from is null && to is null)
        {
            var all = await events
                .OrderBy(e => e.StartAtUtc)
                .ThenBy(e => e.Id)
                .ToListAsync(ct);

            return all.ConvertAll(e => e.ToResponse());
        }

        var (rangeStart, rangeEnd) = EventQueries.ReadRange(
            from, to, defaultDays: 365, MaxRangeDays,
            "Tek istekte en fazla üç yıllık aralık listelenebilir.");

        var found = await events.Overlapping(rangeStart, rangeEnd).ToListAsync(ct);
        var finder = await OccurrenceFinder.LoadAsync(_db, found, ct);

        return found
            .SelectMany(e => finder
                .Find(e, rangeStart, rangeEnd)
                .Select(x => e.ToResponse(x)))
            .OrderBy(e => e.StartAtUtc)
            .ThenBy(e => e.Id)
            .ToList();
    }

    public async Task<EventResponse> GetAsync(int userId, int id, CancellationToken ct)
    {
        var ev = await _db.Events.ReadableBy(userId).FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw EventNotFound();

        return ev.ToResponse();
    }

    // ---------------------------------------------------------------
    // Yazma
    // ---------------------------------------------------------------

    public async Task<EventResponse> CreateAsync(
        int userId, EventRequest request, CancellationToken ct)
    {
        var data = await ReadRequestAsync(userId, request, current: null, ct);
        var ev = new CalendarEvent();

        Apply(ev, data);
        SetRecurrence(ev, data.Rule);

        _db.Events.Add(ev);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(userId, ev.Id, ct);
    }

    public async Task<EventResponse> UpdateAsync(
        int userId, int id, EventRequest request,
        RecurrenceScope scope, DateTime? occurrence, CancellationToken ct)
    {
        var ev = await FindForUpdateAsync(userId, id, ct);
        var data = await ReadRequestAsync(userId, request, ev, ct);
        CalendarEvent saved;

        if (!IsRecurring(ev))
        {
            Apply(ev, data);
            SetRecurrence(ev, data.Rule);
            saved = ev;
        }
        else
        {
            var series = ev.Series ?? ev;
            var originalStart = GetOriginalStart(ev, scope, occurrence);

            saved = scope switch
            {
                RecurrenceScope.This =>
                    UpdateOccurrence(series, originalStart, data),

                RecurrenceScope.Following when originalStart != series.StartAtUtc =>
                    UpdateFollowing(ev, series, originalStart, data),

                _ => UpdateSeries(ev, series, originalStart, data)
            };
        }

        await _db.SaveChangesAsync(ct);

        return await GetAsync(userId, saved.Id, ct);
    }

    public async Task DeleteAsync(
        int userId, int id, RecurrenceScope scope, DateTime? occurrence, CancellationToken ct)
    {
        var ev = await FindForUpdateAsync(userId, id, ct);

        if (!IsRecurring(ev))
        {
            _db.Events.Remove(ev);
        }
        else
        {
            var series = ev.Series ?? ev;
            var originalStart = GetOriginalStart(ev, scope, occurrence);

            if (scope == RecurrenceScope.This)
            {
                CancelOccurrence(series, originalStart);
                RemoveIfEmpty(series);
            }
            else if (scope == RecurrenceScope.Following && originalStart != series.StartAtUtc)
            {
                _db.Events.RemoveRange(
                    series.Overrides.Where(o => o.OriginalStartUtc >= originalStart));
                EndSeriesBefore(series, originalStart);
                RemoveIfEmpty(series);
            }
            else
            {
                _db.Events.Remove(series);
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    // ---------------------------------------------------------------
    // Seri işlemleri
    // ---------------------------------------------------------------

    /// <summary>Yalnızca bu etkinlik: tekrar için istisna kaydı tutulur.</summary>
    private CalendarEvent UpdateOccurrence(
        CalendarEvent series, DateTime originalStart, EventData data)
    {
        // Başka takvime taşınan tekrar seriden ayrılır ve bağımsız olur
        if (data.CalendarId != series.CalendarId)
        {
            CancelOccurrence(series, originalStart);

            var detached = new CalendarEvent { Reminders = ReminderRules.Copy(series) };
            Apply(detached, data);
            _db.Events.Add(detached);

            return detached;
        }

        var target = GetOrAddOverride(series, originalStart);
        target.IsCancelled = false;
        Apply(target, data);

        return target;
    }

    /// <summary>
    /// Bu ve sonraki etkinlikler: seri ikiye bölünür, değişiklik ikinci
    /// parçanın tamamına uygulanır.
    /// </summary>
    private CalendarEvent UpdateFollowing(
        CalendarEvent ev, CalendarEvent series, DateTime originalStart, EventData data)
    {
        var rule = RecurrenceRule.Parse(series.RecurrenceRule!);
        var remaining = rule with
        {
            Count = rule.Count - RecurrenceExpander.CountBefore(series, originalStart)
        };

        var next = new CalendarEvent
        {
            Title = series.Title,
            Description = series.Description,
            Location = series.Location,
            ColorHex = series.ColorHex,
            CalendarId = series.CalendarId,
            CategoryId = series.CategoryId,
            IsAllDay = series.IsAllDay,
            TimeZoneId = series.TimeZoneId,
            StartAtUtc = originalStart,
            EndAtUtc = RecurrenceExpander
                .Expand(series, originalStart, originalStart.AddTicks(1))
                .First(o => o.StartUtc == originalStart).EndUtc,
            RecurrenceRule = remaining.ToString(),
            RecurrenceEndUtc = series.RecurrenceEndUtc,
            Reminders = ReminderRules.Copy(series)
        };

        _db.Events.Add(next);

        foreach (var item in series.Overrides
            .Where(o => o.OriginalStartUtc >= originalStart).ToList())
        {
            item.Series = next;
            next.Overrides.Add(item);
            series.Overrides.Remove(item);
        }

        EndSeriesBefore(series, originalStart);
        RemoveIfEmpty(series);

        // Kullanıcı tekrar sayısını değiştirmediyse kalan tekrarlar korunur
        if (data.Rule?.Count is { } count && count == rule.Count)
            data = data with { Rule = data.Rule with { Count = remaining.Count } };

        return UpdateSeries(ev, next, originalStart, data);
    }

    /// <summary>
    /// Tüm etkinlikler. Kullanıcının ekranda gördüğü değerlere göre neyi
    /// değiştirdiği bulunur ve yalnızca o alanlar seriye uygulanır.
    /// </summary>
    private CalendarEvent UpdateSeries(
        CalendarEvent ev, CalendarEvent series, DateTime originalStart, EventData data)
    {
        if (data.Rule is null)
        {
            // Tekrar kaldırıldı: geriye düzenlenen gün kalır
            _db.Events.RemoveRange(series.Overrides);
            Apply(series, data);
            SetRecurrence(series, null);

            return series;
        }

        var isOverride = ev.SeriesId is not null;
        var zone = TimeZones.Get(data.TimeZoneId);
        var seriesStart = zone.ToLocal(series.StartAtUtc);
        var before = Snapshot.Of(series, zone);
        var shown = isOverride ? Snapshot.Of(ev, zone) : before;

        var shownStart = zone.ToLocal(isOverride ? ev.StartAtUtc : originalStart);
        var newStart = zone.ToLocal(data.StartAtUtc);
        var newLength = zone.ToLocal(data.EndAtUtc) - newStart;
        var shift = newStart - shownStart;
        var dayShift = (newStart.Date - shownStart.Date).Days;

        // Kural değişmediyse ve etkinlik başka güne taşındıysa kural da taşınır
        var oldRule = RecurrenceRule.Parse(series.RecurrenceRule!);
        var movedRule = dayShift == 0
            ? oldRule
            : oldRule.MoveBy(dayShift, DateOnly.FromDateTime(newStart));

        var isSamePattern = data.Rule.Pattern == oldRule.Pattern ||
            data.Rule.Pattern == movedRule.Pattern;

        var rule = !isSamePattern ? data.Rule : movedRule with
        {
            Count = data.Rule.Count,
            Until = data.Rule.Until == oldRule.Until ? movedRule.Until : data.Rule.Until
        };

        if (data.Title != shown.Title) series.Title = data.Title;
        if (data.Description != shown.Description) series.Description = data.Description;
        if (data.Location != shown.Location) series.Location = data.Location;
        if (data.ColorHex != shown.ColorHex) series.ColorHex = data.ColorHex;
        if (data.CategoryId != shown.CategoryId) series.CategoryId = data.CategoryId;
        if (Snapshot.KeyOf(data.Reminders) != shown.Reminders) ReminderRules.Set(series, data.Reminders);

        var length = newLength != shown.Length || data.IsAllDay != shown.IsAllDay
            ? newLength
            : before.Length;

        series.CalendarId = data.CalendarId;
        series.TimeZoneId = data.TimeZoneId;
        series.IsAllDay = data.IsAllDay;
        series.StartAtUtc = zone.ToUtc(seriesStart + shift);
        series.EndAtUtc = zone.ToUtc(seriesStart + shift + length);
        SetRecurrence(series, rule);

        // Gün deseni değişince eski tekrarlara bağlı istisnalar anlamını yitirir
        if (!isSamePattern || (dayShift != 0 && oldRule.WeekOfMonth is not null))
        {
            _db.Events.RemoveRange(series.Overrides);
            return series;
        }

        foreach (var item in series.Overrides)
        {
            UpdateOverride(item, before, series, zone, shift);

            if (item == ev)
                Apply(item, data);
        }

        return series;
    }

    /// <summary>
    /// Serideki değişikliği istisna kaydına yansıtır. Kullanıcının o tekrara
    /// özel değiştirdiği alanlara dokunulmaz.
    /// </summary>
    private static void UpdateOverride(
        CalendarEvent item, Snapshot before, CalendarEvent series,
        TimeZoneInfo zone, TimeSpan shift)
    {
        var current = Snapshot.Of(item, zone);
        var newOriginalStart = zone.ToUtc(
            zone.ToLocal(item.OriginalStartUtc!.Value) + shift);

        if (item.StartAtUtc == item.OriginalStartUtc &&
            current.Length == before.Length &&
            current.IsAllDay == before.IsAllDay)
        {
            var length = Snapshot.Of(series, zone).Length;

            item.StartAtUtc = newOriginalStart;
            item.EndAtUtc = zone.ToUtc(zone.ToLocal(newOriginalStart) + length);
            item.IsAllDay = series.IsAllDay;
            item.TimeZoneId = series.TimeZoneId;
        }

        item.OriginalStartUtc = newOriginalStart;
        item.CalendarId = series.CalendarId;

        if (current.Title == before.Title) item.Title = series.Title;
        if (current.Description == before.Description) item.Description = series.Description;
        if (current.Location == before.Location) item.Location = series.Location;
        if (current.ColorHex == before.ColorHex) item.ColorHex = series.ColorHex;
        if (current.CategoryId == before.CategoryId) item.CategoryId = series.CategoryId;

        // Tüm güne çevrilen serinin hatırlatıcıları saatli kalan tekrara uymaz
        if (current.Reminders == before.Reminders && item.IsAllDay == series.IsAllDay)
            ReminderRules.Set(item, series.Reminders.ConvertAll(r => r.MinutesBefore));
    }

    private void CancelOccurrence(CalendarEvent series, DateTime originalStart) =>
        GetOrAddOverride(series, originalStart).IsCancelled = true;

    private static CalendarEvent GetOrAddOverride(CalendarEvent series, DateTime originalStart)
    {
        var existing = series.Overrides
            .FirstOrDefault(o => o.OriginalStartUtc == originalStart);

        if (existing is not null)
            return existing;

        var item = new CalendarEvent
        {
            Title = series.Title,
            StartAtUtc = originalStart,
            EndAtUtc = originalStart + (series.EndAtUtc - series.StartAtUtc),
            IsAllDay = series.IsAllDay,
            TimeZoneId = series.TimeZoneId,
            CalendarId = series.CalendarId,
            OriginalStartUtc = originalStart,
            Reminders = ReminderRules.Copy(series)
        };

        series.Overrides.Add(item);

        return item;
    }

    /// <summary>Seriyi verilen tekrardan bir gün önce bitirir.</summary>
    private static void EndSeriesBefore(CalendarEvent series, DateTime originalStart)
    {
        var lastDay = TimeZones.Get(series.TimeZoneId)
            .ToLocalDate(originalStart).AddDays(-1);

        series.RecurrenceRule = (RecurrenceRule.Parse(series.RecurrenceRule!) with
        {
            Count = null,
            Until = lastDay
        }).ToString();

        series.RecurrenceEndUtc = RecurrenceExpander.GetSeriesEnd(series);
    }

    /// <summary>Bütün tekrarları tek tek silinmiş seriyi veritabanında bırakmaz.</summary>
    private void RemoveIfEmpty(CalendarEvent series)
    {
        var overrides = series.Overrides
            .Where(o => _db.Entry(o).State != EntityState.Deleted)
            .ToList();

        if (series.RecurrenceEndUtc is not { } end || overrides.Any(o => !o.IsCancelled))
            return;

        var cancelled = overrides
            .Select(o => o.OriginalStartUtc!.Value)
            .ToHashSet();

        var isEmpty = RecurrenceExpander
            .Expand(series, series.StartAtUtc, end.AddTicks(1))
            .All(o => cancelled.Contains(o.StartUtc));

        if (isEmpty)
            _db.Events.Remove(series);
    }

    private static void SetRecurrence(CalendarEvent ev, RecurrenceRule? rule)
    {
        if (rule is null)
        {
            ev.RecurrenceRule = null;
            ev.RecurrenceEndUtc = null;
            return;
        }

        // Yaz saatine geçilen gün 23 veya 25 saat sürebilir
        var tolerance = ev.IsAllDay ? TimeSpan.FromHours(1) : TimeSpan.Zero;

        if (ev.EndAtUtc - ev.StartAtUtc > TimeSpan.FromDays(rule.ShortestGapDays) + tolerance)
        {
            throw ApiException.Invalid(
                nameof(EventRequest.RecurrenceRule),
                "Etkinlik, bir sonraki tekrarı başlamadan bitmelidir.");
        }

        var zone = TimeZones.Get(ev.TimeZoneId);
        var start = zone.ToLocal(ev.StartAtUtc);
        var firstDay = rule.AlignStart(DateOnly.FromDateTime(start));
        var days = firstDay.DayNumber - DateOnly.FromDateTime(start).DayNumber;

        if (rule.Until < firstDay)
        {
            throw ApiException.Invalid(
                nameof(EventRequest.RecurrenceRule),
                "Tekrarın bitiş tarihi ilk etkinlikten önce olamaz.");
        }

        if (days > 0)
        {
            var end = zone.ToLocal(ev.EndAtUtc);
            ev.StartAtUtc = zone.ToUtc(start.AddDays(days));
            ev.EndAtUtc = zone.ToUtc(end.AddDays(days));
        }

        ev.RecurrenceRule = rule.ToString();
        ev.RecurrenceEndUtc = RecurrenceExpander.GetSeriesEnd(ev);
    }

    private static DateTime GetOriginalStart(
        CalendarEvent ev, RecurrenceScope scope, DateTime? occurrence)
    {
        // İstisna kaydı hangi tekrarın yerine geçtiğini zaten bilir
        if (ev.OriginalStartUtc is { } originalStart)
            return originalStart;

        if (occurrence is null)
        {
            return scope == RecurrenceScope.All
                ? ev.StartAtUtc
                : throw ApiException.Invalid(
                    nameof(occurrence), "Hangi tekrarın değişeceği belirtilmelidir.");
        }

        var start = EventQueries.ToUtc(occurrence.Value);

        return RecurrenceExpander.IsOccurrence(ev, start)
            ? start
            : throw ApiException.NotFound("Seride bu zamanda başlayan bir etkinlik yok.");
    }

    // ---------------------------------------------------------------
    // Yardımcılar
    // ---------------------------------------------------------------

    /// <summary>İstekten okunan, doğrulanmış ve normalize edilmiş değerler.</summary>
    private sealed record EventData(
        string Title,
        string? Description,
        string? Location,
        string? ColorHex,
        int CalendarId,
        int? CategoryId,
        bool IsAllDay,
        string TimeZoneId,
        DateTime StartAtUtc,
        DateTime EndAtUtc,
        RecurrenceRule? Rule,
        List<int> Reminders);

    /// <summary>Bir etkinliğin değişiklik öncesi değerleri.</summary>
    private sealed record Snapshot(
        string Title,
        string? Description,
        string? Location,
        string? ColorHex,
        int? CategoryId,
        bool IsAllDay,
        TimeSpan Length,
        string Reminders)
    {
        public static Snapshot Of(CalendarEvent ev, TimeZoneInfo zone) => new(
            ev.Title, ev.Description, ev.Location, ev.ColorHex,
            ev.CategoryId, ev.IsAllDay,
            zone.ToLocal(ev.EndAtUtc) - zone.ToLocal(ev.StartAtUtc),
            KeyOf(ev.Reminders.Select(r => r.MinutesBefore)));

        /// <summary>Hatırlatma zamanlarını sıralarından bağımsız karşılaştırmak için.</summary>
        public static string KeyOf(IEnumerable<int> reminders) =>
            string.Join(',', reminders.Order());
    }

    private async Task<CalendarEvent> FindForUpdateAsync(
        int userId, int id, CancellationToken ct) =>
        await _db.Events
            .Include(e => e.Reminders)
            .Include(e => e.Overrides).ThenInclude(o => o.Reminders)
            .Include(e => e.Series!.Reminders)
            .Include(e => e.Series!.Overrides).ThenInclude(o => o.Reminders)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e =>
                e.Id == id && e.Calendar.UserId == userId && !e.IsCancelled, ct)
        ?? throw EventNotFound();

    private async Task<EventData> ReadRequestAsync(
        int userId, EventRequest request, CalendarEvent? current, CancellationToken ct)
    {
        var calendarId = request.CalendarId
            ?? current?.CalendarId
            ?? await _calendars.GetDefaultIdAsync(userId, ct);

        if (!await _db.Calendars.AnyAsync(
            c => c.Id == calendarId && c.UserId == userId, ct))
        {
            throw ApiException.Invalid(
                nameof(request.CalendarId), "Takvim bulunamadı.");
        }

        if (request.CategoryId is not null && !await _db.Categories.AnyAsync(
            c => c.Id == request.CategoryId &&
                (c.UserId == null || c.UserId == userId), ct))
        {
            throw ApiException.Invalid(
                nameof(request.CategoryId), "Kategori bulunamadı.");
        }

        var timeZoneId = NullIfEmpty(request.TimeZoneId)
            ?? current?.TimeZoneId
            ?? TimeZones.Default;

        var (start, end) = GetTimes(request, TimeZones.Get(timeZoneId));
        var rule = NullIfEmpty(request.RecurrenceRule);

        return new EventData(
            request.Title.Trim(),
            NullIfEmpty(request.Description),
            NullIfEmpty(request.Location),
            NullIfEmpty(request.ColorHex)?.ToUpperInvariant(),
            calendarId,
            request.CategoryId,
            request.IsAllDay,
            timeZoneId,
            start,
            end,
            rule is null ? null : RecurrenceRule.Parse(rule),
            ReadReminders(request, current));
    }

    /// <summary>
    /// İstekte hatırlatıcı yoksa mevcutlar korunur. Etkinlik tüm güne (veya
    /// saatli hâle) çevrildiyse açık olanlar yeni biçime uyarlanır.
    /// </summary>
    private static List<int> ReadReminders(EventRequest request, CalendarEvent? current)
    {
        if (request.Reminders is not null || current is null)
            return request.Reminders ?? [];

        return current.IsAllDay == request.IsAllDay
            ? current.Reminders.ConvertAll(r => r.MinutesBefore)
            : current.Reminders
                .Where(r => r.IsEnabled)
                .Select(r => ReminderRules.Convert(r.MinutesBefore, request.IsAllDay))
                .Distinct()
                .ToList();
    }

    /// <summary>
    /// Zamanları UTC'ye çevirir. Tüm gün etkinliklerinde başlangıç ve bitiş,
    /// etkinliğin saat dilimindeki gün başlangıçlarına yuvarlanır.
    /// </summary>
    private static (DateTime Start, DateTime End) GetTimes(
        EventRequest request, TimeZoneInfo zone)
    {
        var start = EventQueries.ToUtc(request.StartAtUtc!.Value);
        var end = EventQueries.ToUtc(request.EndAtUtc!.Value);

        if (!request.IsAllDay)
            return (start, end);

        var firstDay = zone.ToLocal(start).Date;
        var localEnd = zone.ToLocal(end);
        var endDay = localEnd.TimeOfDay == TimeSpan.Zero
            ? localEnd.Date
            : localEnd.Date.AddDays(1);

        if (endDay <= firstDay)
            endDay = firstDay.AddDays(1);

        return (zone.ToUtc(firstDay), zone.ToUtc(endDay));
    }

    private static void Apply(CalendarEvent ev, EventData data)
    {
        ev.Title = data.Title;
        ev.Description = data.Description;
        ev.Location = data.Location;
        ev.ColorHex = data.ColorHex;
        ev.CalendarId = data.CalendarId;
        ev.CategoryId = data.CategoryId;
        ev.IsAllDay = data.IsAllDay;
        ev.TimeZoneId = data.TimeZoneId;
        ev.StartAtUtc = data.StartAtUtc;
        ev.EndAtUtc = data.EndAtUtc;
        ReminderRules.Set(ev, data.Reminders);
    }

    private static bool IsRecurring(CalendarEvent ev) =>
        ev.RecurrenceRule is not null || ev.SeriesId is not null;

    private static ApiException EventNotFound() =>
        ApiException.NotFound("Etkinlik bulunamadı.");

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
