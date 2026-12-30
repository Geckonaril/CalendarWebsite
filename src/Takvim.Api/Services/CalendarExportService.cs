using System.Text;
using Microsoft.EntityFrameworkCore;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Api.Services;

public record ExportFile(string Name, byte[] Content);

/// <summary>
/// Kullanıcının takvimlerini iCalendar (.ics) dosyasına çevirir. Dosya Google
/// Takvim, Outlook ve telefon takvimlerinde açılabilir.
/// </summary>
public class CalendarExportService
{
    private readonly AppDbContext _db;

    public CalendarExportService(AppDbContext db)
    {
        _db = db;
    }

    /// <param name="calendarId">Verilmezse bütün takvimler tek dosyada toplanır.</param>
    public async Task<ExportFile> ExportAsync(int userId, int? calendarId, CancellationToken ct)
    {
        var calendarName = "Takvim+";

        if (calendarId is not null)
        {
            calendarName = await _db.Calendars
                .Where(c => c.Id == calendarId && c.UserId == userId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(ct)
                ?? throw ApiException.NotFound("Takvim bulunamadı.");
        }

        // İptal edilen tekrarlar da okunur: dosyada serinin atlanan günüdür
        var events = await _db.Events
            .AsNoTracking()
            .Include(e => e.Category)
            .Include(e => e.Reminders)
            .Where(e => e.Calendar.UserId == userId && (calendarId == null ||
                e.CalendarId == calendarId || e.Series!.CalendarId == calendarId))
            .OrderBy(e => e.StartAtUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(ct);

        return new ExportFile(
            $"{ToFileName(calendarName)}.ics",
            Write(calendarName, events, e => calendarId is null || e.CalendarId == calendarId));
    }

    private static byte[] Write(
        string calendarName, List<CalendarEvent> events, Func<CalendarEvent, bool> isIncluded)
    {
        var ics = new IcsWriter();
        var overrides = events
            .Where(e => e.SeriesId is not null)
            .ToLookup(e => e.SeriesId!.Value);
        var roots = events
            .Where(e => e.SeriesId is null && isIncluded(e))
            .ToList();
        var rootIds = roots.Select(e => e.Id).ToHashSet();

        ics.Line("BEGIN:VCALENDAR");
        ics.Line("VERSION:2.0");
        ics.Line("PRODID:-//Takvim+//BLM4581//TR");
        ics.Line("CALSCALE:GREGORIAN");
        ics.Line("METHOD:PUBLISH");
        ics.Text("X-WR-CALNAME", calendarName);

        WriteTimeZones(ics, roots);

        foreach (var ev in roots)
        {
            if (ev.RecurrenceRule is null)
                WriteSingle(ics, ev);
            else
                WriteSeries(ics, ev, overrides[ev.Id].ToList(), isIncluded);
        }

        // Serisi başka takvimde kalan tekrar, tek başına bir etkinliktir
        foreach (var ev in events.Where(e =>
            e.SeriesId is { } id && !rootIds.Contains(id) && !e.IsCancelled && isIncluded(e)))
        {
            WriteSingle(ics, ev);
        }

        ics.Line("END:VCALENDAR");
        return ics.ToBytes();
    }

    /// <summary>Yalnızca saatli serilerde kullanılan saat dilimleri tanımlanır.</summary>
    private static void WriteTimeZones(IcsWriter ics, List<CalendarEvent> events)
    {
        foreach (var group in events
            .Where(e => e.RecurrenceRule is not null && !e.IsAllDay)
            .GroupBy(e => e.TimeZoneId))
        {
            var openEnd = DateTime.UtcNow.AddYears(10);

            ics.TimeZone(
                group.Key,
                group.Min(e => e.StartAtUtc).Date.AddDays(-1),
                group.Max(e => e.RecurrenceEndUtc ?? openEnd));
        }
    }

    private static void WriteSingle(IcsWriter ics, CalendarEvent ev)
    {
        Begin(ics, ev.Id);
        WriteTimes(ics, ev, zoneId: null);
        WriteDetails(ics, ev);
    }

    private static void WriteSeries(
        IcsWriter ics, CalendarEvent series, List<CalendarEvent> overrides,
        Func<CalendarEvent, bool> isIncluded)
    {
        var zoneId = series.TimeZoneId;

        // Serinin iptal edilen veya başka takvime taşınan tekrarları
        var skipped = overrides.Where(e => e.IsCancelled || !isIncluded(e)).ToList();

        Begin(ics, series.Id);
        WriteTimes(ics, series, zoneId);
        ics.Line($"RRULE:{ToIcs(RecurrenceRule.Parse(series.RecurrenceRule!), series)}");

        foreach (var ev in skipped)
            WriteTime(ics, "EXDATE", ev.OriginalStartUtc!.Value, series, zoneId);

        WriteDetails(ics, series);

        // Tek başına değiştirilen tekrarlar aynı UID ile ayrıca yazılır
        foreach (var ev in overrides.Except(skipped))
        {
            Begin(ics, series.Id);
            WriteTime(ics, "RECURRENCE-ID", ev.OriginalStartUtc!.Value, series, zoneId);
            WriteTimes(ics, ev, zoneId);
            WriteDetails(ics, ev);
        }
    }

    private static void Begin(IcsWriter ics, int id)
    {
        ics.Line("BEGIN:VEVENT");
        ics.Line($"UID:etkinlik-{id}@takvim-plus");
        ics.Utc("DTSTAMP", DateTime.UtcNow);
    }

    private static void WriteTimes(IcsWriter ics, CalendarEvent ev, string? zoneId)
    {
        WriteTime(ics, "DTSTART", ev.StartAtUtc, ev, zoneId);
        WriteTime(ics, "DTEND", ev.EndAtUtc, ev, zoneId);
    }

    /// <param name="zoneId">Etkinlik tekrarlanıyorsa serinin saat dilimi.</param>
    private static void WriteTime(
        IcsWriter ics, string name, DateTime utc, CalendarEvent ev, string? zoneId)
    {
        if (ev.IsAllDay)
            ics.Date(name, TimeZones.Get(ev.TimeZoneId).ToLocalDate(utc));
        else if (zoneId is not null)
            ics.Local(name, utc, zoneId);
        else
            ics.Utc(name, utc);
    }

    private static void WriteDetails(IcsWriter ics, CalendarEvent ev)
    {
        ics.Text("SUMMARY", ev.Title);
        ics.Text("DESCRIPTION", ev.Description);
        ics.Text("LOCATION", ev.Location);
        ics.Text("CATEGORIES", ev.Category?.Name);

        foreach (var minutes in ev.Reminders
            .Where(r => r.IsEnabled)
            .Select(r => r.MinutesBefore)
            .Order())
        {
            ics.Line("BEGIN:VALARM");
            ics.Line("ACTION:DISPLAY");
            ics.Text("DESCRIPTION", ev.Title);
            ics.Line($"TRIGGER:{(minutes > 0 ? "-" : "")}PT{Math.Abs(minutes)}M");
            ics.Line("END:VALARM");
        }

        ics.Line("END:VEVENT");
    }

    /// <summary>
    /// Kuralın dosyadaki hâli. Saatli etkinliklerde bitiş gün olarak değil,
    /// o günün son anı olarak (UTC) yazılmak zorundadır.
    /// </summary>
    private static string ToIcs(RecurrenceRule rule, CalendarEvent series)
    {
        if (rule.Until is not { } until || series.IsAllDay)
            return rule.ToString();

        var end = TimeZones.Get(series.TimeZoneId)
            .ToUtc(until.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .AddSeconds(-1);
        return $"{rule with { Until = null }};UNTIL={IcsWriter.FormatUtc(end)}";
    }

    /// <summary>"Dönem Projesi" → "donem-projesi"</summary>
    private static string ToFileName(string name)
    {
        var result = new StringBuilder();

        foreach (var c in SearchText.Fold(name))
        {
            if (char.IsAsciiLetterOrDigit(c))
                result.Append(c);
            else if (result.Length > 0 && result[^1] != '-')
                result.Append('-');
        }

        return result.ToString().Trim('-') is { Length: > 0 } text ? text : "takvim";
    }
}
