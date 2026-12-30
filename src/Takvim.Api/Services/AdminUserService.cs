using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>
/// Yöneticinin kullanıcı işlemleri: listeleme, rol değiştirme, hesabı
/// askıya alma ve silme.
/// </summary>
public class AdminUserService
{
    /// <summary>Yönetici sayısını azaltabilecek işlemleri sıraya koyan kilit.</summary>
    private const long AdminLockKey = 4581_07;

    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly ILogger<AdminUserService> _logger;

    public AdminUserService(
        AppDbContext db,
        UserManager<AppUser> users,
        ILogger<AdminUserService> logger)
    {
        _db = db;
        _users = users;
        _logger = logger;
    }

    // ---------------------------------------------------------------
    // Okuma
    // ---------------------------------------------------------------

    public async Task<AdminStatsResponse> GetStatsAsync(CancellationToken ct)
    {
        var weekAgo = DateTime.UtcNow.AddDays(-7);

        return new AdminStatsResponse(
            Users: await _db.Users.CountAsync(ct),
            NewUsers: await _db.Users.CountAsync(u => u.CreatedAtUtc >= weekAgo, ct),
            ActiveUsers: await _db.Users.CountAsync(u => u.LastLoginAtUtc >= weekAgo, ct),
            Admins: await AdminIds.CountAsync(ct),
            SuspendedUsers: await _db.Users.CountAsync(u => !u.IsActive, ct),
            Calendars: await _db.Calendars.CountAsync(ct),
            // Seri istisnaları ayrı etkinlik sayılmaz
            Events: await _db.Events.CountAsync(e => e.SeriesId == null, ct),
            Reminders: await _db.Reminders.CountAsync(ct));
    }

    /// <summary>Kullanıcılar, en yeni kayıt önce.</summary>
    public async Task<PagedResponse<AdminUserResponse>> ListAsync(
        AdminUserQuery query, CancellationToken ct)
    {
        IQueryable<AppUser> users = _db.Users;

        if (query.Role is { } role)
            users = users.Where(u => AdminIds.Contains(u.Id) == (role == UserRole.Admin));

        if (query.IsActive is { } isActive)
            users = users.Where(u => u.IsActive == isActive);

        foreach (var word in SearchText.Fold(query.Q ?? "").Split(
            (char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            users = users.Where(u =>
                SearchText.Translate(u.Name, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word) ||
                SearchText.Translate(u.Email, SearchText.Letters, SearchText.Replacements)
                    .ToLower().Contains(word));
        }

        return new PagedResponse<AdminUserResponse>(
            await Project(users
                .OrderByDescending(u => u.CreatedAtUtc)
                .ThenByDescending(u => u.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)).ToListAsync(ct),
            query.Page,
            query.PageSize,
            await users.CountAsync(ct));
    }

    public async Task<AdminUserResponse> GetAsync(int id, CancellationToken ct) =>
        await Project(_db.Users.Where(u => u.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw UserNotFound();

    // ---------------------------------------------------------------
    // Değiştirme
    // ---------------------------------------------------------------

    public async Task<AdminUserResponse> SetRoleAsync(
        int adminId, int userId, UserRole role, CancellationToken ct)
    {
        await ChangeAsync(adminId, userId, async user =>
        {
            var isAdmin = await _users.IsInRoleAsync(user, Roles.Admin);

            if (role == UserRole.Admin && !isAdmin)
                EnsureSucceeded(await _users.AddToRoleAsync(user, Roles.Admin));

            if (role == UserRole.User && isAdmin)
            {
                EnsureSucceeded(await _users.RemoveFromRoleAsync(user, Roles.Admin));

                if (!await _users.IsInRoleAsync(user, Roles.User))
                    EnsureSucceeded(await _users.AddToRoleAsync(user, Roles.User));
            }
        }, ct);

        _logger.LogInformation(
            "Yönetici {AdminId}, kullanıcı {UserId} rolünü {Role} yaptı.",
            adminId, userId, role);

        return await GetAsync(userId, ct);
    }

    public async Task<AdminUserResponse> SetActiveAsync(
        int adminId, int userId, bool isActive, CancellationToken ct)
    {
        await ChangeAsync(adminId, userId, user =>
        {
            user.IsActive = isActive;
            return _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation(
            "Yönetici {AdminId}, kullanıcı {UserId} hesabını {Status}.",
            adminId, userId, isActive ? "yeniden açtı" : "askıya aldı");

        return await GetAsync(userId, ct);
    }

    /// <summary>Hesabı takvimleri, etkinlikleri ve kategorileriyle birlikte siler.</summary>
    public async Task DeleteAsync(int adminId, int userId, CancellationToken ct)
    {
        await ChangeAsync(adminId, userId, user =>
        {
            _db.Users.Remove(user);
            return _db.SaveChangesAsync(ct);
        }, ct);

        _logger.LogInformation(
            "Yönetici {AdminId}, kullanıcı {UserId} hesabını sildi.", adminId, userId);
    }

    /// <summary>
    /// Yönetici kendi hesabını değiştiremez ve işlemler sırayla yapılır: iki
    /// yönetici aynı anda birbirinin yetkisini alıp sistemi yöneticisiz
    /// bırakamaz.
    /// </summary>
    private async Task ChangeAsync(
        int adminId, int userId, Func<AppUser, Task> change, CancellationToken ct)
    {
        if (adminId == userId)
            throw ApiException.Conflict("Kendi hesabında bu işlemi yapamazsın.");

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        // Kilit, işlem bitince kendiliğinden bırakılır
        await _db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({AdminLockKey})", ct);

        // Kilit beklenirken bu yöneticinin yetkisi alınmış olabilir
        var isStillAdmin = await _db.Users.AnyAsync(
            u => u.Id == adminId && u.IsActive && AdminIds.Contains(u.Id), ct);

        if (!isStillAdmin)
            throw ApiException.Forbidden("Yönetici yetkin kaldırılmış.");

        await change(await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw UserNotFound());

        await transaction.CommitAsync(ct);
    }

    // ---------------------------------------------------------------
    // Yardımcılar
    // ---------------------------------------------------------------

    private IQueryable<int> AdminIds =>
        from userRole in _db.UserRoles
        join role in _db.Roles on userRole.RoleId equals role.Id
        where role.Name == Roles.Admin
        select userRole.UserId;

    private IQueryable<AdminUserResponse> Project(IQueryable<AppUser> users) =>
        users.Select(u => new AdminUserResponse(
            u.Id,
            u.Name,
            u.Email!,
            AdminIds.Contains(u.Id) ? UserRole.Admin : UserRole.User,
            u.IsActive,
            u.CreatedAtUtc,
            u.LastLoginAtUtc,
            u.Calendars.Count,
            u.Calendars.SelectMany(c => c.Events).Count(e => e.SeriesId == null)));

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(", ", result.Errors.Select(x => x.Description)));
        }
    }

    private static ApiException UserNotFound() =>
        ApiException.NotFound("Kullanıcı bulunamadı.");
}
