using Microsoft.EntityFrameworkCore;
using Takvim.Api.Data;
using Takvim.Api.Models;

namespace Takvim.Api.Services.Recurrence;

/// <summary>
/// Tekil etkinliklerin ve serilerin bir aralıktaki tekrarlarını bulur.
/// Kullanıcının değiştirdiği veya sildiği tekrarlar seriden üretilmez;
/// onların yerine kendi istisna kayıtları geçer.
/// </summary>
public sealed class OccurrenceFinder
{
    private readonly HashSet<(int SeriesId, DateTime StartUtc)> _replaced;

    private OccurrenceFinder(HashSet<(int, DateTime)> replaced)
    {
        _replaced = replaced;
    }

    /// <summary>Verilen etkinlikler için gereken istisna bilgisini yükler.</summary>
    public static async Task<OccurrenceFinder> LoadAsync(
        AppDbContext db, IEnumerable<CalendarEvent> events, CancellationToken ct)
    {
        var seriesIds = events
            .Where(e => e.RecurrenceRule is not null)
            .Select(e => e.Id)
            .ToList();

        if (seriesIds.Count == 0)
            return new OccurrenceFinder([]);

        var replaced = await db.Events
            .Where(e => e.SeriesId != null && seriesIds.Contains(e.SeriesId.Value))
            .Select(e => new { e.SeriesId, e.OriginalStartUtc })
            .ToListAsync(ct);

        return new OccurrenceFinder(replaced
            .Select(x => (x.SeriesId!.Value, x.OriginalStartUtc!.Value))
            .ToHashSet());
    }

    /// <summary>[from, to) aralığıyla kesişen tekrarlar, zaman sırasıyla.</summary>
    public IEnumerable<Occurrence> Find(CalendarEvent ev, DateTime from, DateTime to)
    {
        if (ev.RecurrenceRule is not null)
        {
            return RecurrenceExpander.Expand(ev, from, to)
                .Where(x => !_replaced.Contains((ev.Id, x.StartUtc)));
        }

        var isInRange = ev.StartAtUtc < to &&
            (ev.EndAtUtc > from || ev.StartAtUtc >= from);

        return isInRange ? [new Occurrence(ev.StartAtUtc, ev.EndAtUtc)] : [];
    }

    /// <summary>Aralıktaki ilk tekrar.</summary>
    public Occurrence? FindFirst(CalendarEvent ev, DateTime from, DateTime to) =>
        from < to ? Find(ev, from, to).Select(x => (Occurrence?)x).FirstOrDefault() : null;

    /// <summary>Aralıkta, verilen ana kadar bitmiş son tekrar.</summary>
    public Occurrence? FindLastEnded(CalendarEvent ev, DateTime from, DateTime to, DateTime now)
    {
        if (from < ev.StartAtUtc)
            from = ev.StartAtUtc;

        if (to > now)
            to = now;

        // Yıllardır süren bir serinin bütün tekrarlarını açmamak için
        // önce yakın geçmişe bakılır
        foreach (var start in new[] { to.AddDays(-60), to.AddDays(-800), from })
        {
            var last = Find(ev, start > from ? start : from, to)
                .Where(x => x.EndUtc <= now)
                .Select(x => (Occurrence?)x)
                .LastOrDefault();

            if (last is not null || start <= from)
                return last;
        }

        return null;
    }
}
