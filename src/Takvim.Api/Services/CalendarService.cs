using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>Kullanıcının takvimlerini yönetir.</summary>
public class CalendarService
{
    private const string DefaultName = "Takvimim";
    private const string DefaultColor = "#3563E9";

    private static readonly Expression<Func<Calendar, CalendarResponse>> ToResponse =
        c => new CalendarResponse(
            c.Id,
            c.Name,
            c.Description,
            c.ColorHex,
            c.IsVisible,
            c.IsDefault,
            // Seri istisnaları ayrı etkinlik sayılmaz
            c.Events.Count(e => e.SeriesId == null));

    private readonly AppDbContext _db;

    public CalendarService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<CalendarResponse>> ListAsync(int userId, CancellationToken ct)
    {
        await GetDefaultIdAsync(userId, ct);

        return await _db.Calendars
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault)
            .ThenBy(c => c.Name)
            .Select(ToResponse)
            .ToListAsync(ct);
    }

    public async Task<CalendarResponse> GetAsync(int userId, int id, CancellationToken ct) =>
        await _db.Calendars
            .Where(c => c.Id == id && c.UserId == userId)
            .Select(ToResponse)
            .FirstOrDefaultAsync(ct)
        ?? throw ApiException.NotFound("Takvim bulunamadı.");

    public async Task<CalendarResponse> CreateAsync(
        int userId, CalendarRequest request, CancellationToken ct)
    {
        // İlk takvim her zaman varsayılan olsun
        await GetDefaultIdAsync(userId, ct);

        var calendar = new Calendar { UserId = userId };
        await SaveAsync(calendar, request, ct);

        return await GetAsync(userId, calendar.Id, ct);
    }

    public async Task<CalendarResponse> UpdateAsync(
        int userId, int id, CalendarRequest request, CancellationToken ct)
    {
        var calendar = await FindAsync(userId, id, ct);
        await SaveAsync(calendar, request, ct);

        return await GetAsync(userId, id, ct);
    }

    /// <summary>
    /// Takvimi siler. moveTo verilirse etkinlikleri o takvime taşınır,
    /// verilmezse takvimle birlikte silinir.
    /// </summary>
    public async Task DeleteAsync(int userId, int id, int? moveTo, CancellationToken ct)
    {
        var calendar = await FindAsync(userId, id, ct);

        if (calendar.IsDefault)
        {
            throw ApiException.Conflict(
                "Varsayılan takvim silinemez. Önce başka bir takvimi varsayılan yap.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        if (moveTo is not null)
        {
            var targetExists = moveTo != id && await _db.Calendars.AnyAsync(
                c => c.Id == moveTo && c.UserId == userId, ct);

            if (!targetExists)
            {
                throw ApiException.Invalid(
                    nameof(moveTo), "Etkinliklerin taşınacağı takvim bulunamadı.");
            }

            await _db.Events
                .Where(e => e.CalendarId == id)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(e => e.CalendarId, moveTo.Value), ct);
        }

        _db.Calendars.Remove(calendar);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Varsayılan takvimin kimliğini döndürür; kullanıcının hiç takvimi
    /// yoksa oluşturur.
    /// </summary>
    public async Task<int> GetDefaultIdAsync(int userId, CancellationToken ct)
    {
        if (await FindDefaultIdAsync(userId, ct) is { } existing)
            return existing;

        var calendar = new Calendar
        {
            Name = DefaultName,
            ColorHex = DefaultColor,
            IsDefault = true,
            UserId = userId
        };

        _db.Calendars.Add(calendar);

        try
        {
            await _db.SaveChangesAsync(ct);
            return calendar.Id;
        }
        catch (DbUpdateException ex) when (ex.InnerException is
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı anda gelen başka bir istek takvimi bizden önce oluşturdu
            _db.Entry(calendar).State = EntityState.Detached;
            return (await FindDefaultIdAsync(userId, ct))!.Value;
        }
    }

    private Task<int?> FindDefaultIdAsync(int userId, CancellationToken ct) =>
        _db.Calendars
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault)
            .ThenBy(c => c.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);

    private async Task<Calendar> FindAsync(int userId, int id, CancellationToken ct) =>
        await _db.Calendars
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
        ?? throw ApiException.NotFound("Takvim bulunamadı.");

    private async Task SaveAsync(
        Calendar calendar, CalendarRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var foldedName = SearchText.Fold(name);

        if (await _db.Calendars.AnyAsync(
            c => c.UserId == calendar.UserId && c.Id != calendar.Id &&
                SearchText.Translate(c.Name, SearchText.Letters, SearchText.Replacements)
                    .ToLower() == foldedName, ct))
        {
            throw ApiException.Invalid(
                nameof(request.Name), "Bu adda bir takvimin zaten var.");
        }

        calendar.Name = name;
        calendar.Description = string.IsNullOrWhiteSpace(request.Description)
            ? null
            : request.Description.Trim();
        calendar.ColorHex = request.ColorHex.ToUpperInvariant();
        calendar.IsVisible = request.IsVisible;

        if (calendar.Id == 0)
            _db.Calendars.Add(calendar);

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        // Varsayılan işareti kaldırılamaz, yalnızca başka bir takvime verilebilir
        if (request.IsDefault && !calendar.IsDefault)
        {
            await _db.Calendars
                .Where(c => c.UserId == calendar.UserId && c.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDefault, false), ct);

            calendar.IsDefault = true;
        }

        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
