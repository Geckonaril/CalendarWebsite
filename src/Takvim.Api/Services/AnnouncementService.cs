using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>Duyuruların yayınlanması ve listelenmesi.</summary>
public class AnnouncementService
{
    private readonly AppDbContext _db;

    public AnnouncementService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Son gün, sunucunun değil Türkiye'nin gününe göre değerlendirilir.</summary>
    private static DateOnly Today =>
        TimeZones.Get(TimeZones.Default).ToLocalDate(DateTime.UtcNow);

    /// <summary>En yeni önce; onlyActive ise yalnızca süresi dolmayanlar.</summary>
    public Task<List<AnnouncementResponse>> ListAsync(bool onlyActive, CancellationToken ct)
    {
        var today = Today;

        return _db.Announcements
            .Where(a => !onlyActive || a.LastDay == null || a.LastDay >= today)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ThenByDescending(a => a.Id)
            .Select(ToResponse(today))
            .ToListAsync(ct);
    }

    public async Task<AnnouncementResponse> GetAsync(int id, CancellationToken ct) =>
        await _db.Announcements
            .Where(a => a.Id == id)
            .Select(ToResponse(Today))
            .FirstOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<AnnouncementResponse> CreateAsync(
        AnnouncementRequest request, CancellationToken ct)
    {
        var announcement = new Announcement();
        Apply(announcement, request);

        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(announcement.Id, ct);
    }

    public async Task<AnnouncementResponse> UpdateAsync(
        int id, AnnouncementRequest request, CancellationToken ct)
    {
        Apply(await FindAsync(id, ct), request);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        _db.Announcements.Remove(await FindAsync(id, ct));
        await _db.SaveChangesAsync(ct);
    }

    private static void Apply(Announcement announcement, AnnouncementRequest request)
    {
        // Süresi dolmuş duyurunun metni düzeltilebilir, ama yeni son gün geçmişte olamaz
        if (request.LastDay < Today && request.LastDay != announcement.LastDay)
        {
            throw ApiException.Invalid(
                nameof(request.LastDay), "Son gün geçmişte olamaz.");
        }

        announcement.Title = request.Title.Trim();
        announcement.Message = request.Message.Trim();
        announcement.LastDay = request.LastDay;
    }

    private async Task<Announcement> FindAsync(int id, CancellationToken ct) =>
        await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct)
        ?? throw NotFound();

    private static Expression<Func<Announcement, AnnouncementResponse>> ToResponse(
        DateOnly today) =>
        a => new AnnouncementResponse(
            a.Id, a.Title, a.Message, a.CreatedAtUtc, a.LastDay,
            a.LastDay == null || a.LastDay >= today);

    private static ApiException NotFound() =>
        ApiException.NotFound("Duyuru bulunamadı.");
}
