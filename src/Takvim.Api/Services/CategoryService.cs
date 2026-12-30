using Microsoft.EntityFrameworkCore;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>
/// Kategorileri yönetir. Kullanıcı hazır kategorileri ve kendi
/// kategorilerini görür, yalnızca kendi kategorilerini değiştirebilir.
/// Hazır kategorileri (UserId boş) yöneticiler düzenler.
/// </summary>
public class CategoryService
{
    private readonly AppDbContext _db;

    public CategoryService(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<CategoryResponse>> ListAsync(int userId, CancellationToken ct) =>
        Project(Visible(userId)
            .OrderBy(c => c.UserId != null)
            .ThenBy(c => c.UserId == null ? c.Id : 0)
            .ThenBy(c => c.Name), userId)
            .ToListAsync(ct);

    public async Task<CategoryResponse> GetAsync(int userId, int id, CancellationToken ct) =>
        await Project(Visible(userId).Where(c => c.Id == id), userId)
            .FirstOrDefaultAsync(ct)
        ?? throw ApiException.NotFound("Kategori bulunamadı.");

    public async Task<CategoryResponse> CreateAsync(
        int userId, CategoryRequest request, CancellationToken ct)
    {
        var category = new Category { UserId = userId };
        await ApplyAsync(category, Visible(userId), request, ct);

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);

        return await GetAsync(userId, category.Id, ct);
    }

    public async Task<CategoryResponse> UpdateAsync(
        int userId, int id, CategoryRequest request, CancellationToken ct)
    {
        var category = await FindOwnAsync(userId, id, ct);
        await ApplyAsync(category, Visible(userId), request, ct);

        await _db.SaveChangesAsync(ct);

        return await GetAsync(userId, id, ct);
    }

    /// <summary>Kategoriyi siler; etkinlikleri silinmez, kategorisiz kalır.</summary>
    public async Task DeleteAsync(int userId, int id, CancellationToken ct)
    {
        _db.Categories.Remove(await FindOwnAsync(userId, id, ct));
        await _db.SaveChangesAsync(ct);
    }

    // ---------------------------------------------------------------
    // Hazır kategoriler (yönetici)
    // ---------------------------------------------------------------

    public Task<List<CategoryResponse>> ListSharedAsync(CancellationToken ct) =>
        ProjectShared(Shared().OrderBy(c => c.Id)).ToListAsync(ct);

    public async Task<CategoryResponse> GetSharedAsync(int id, CancellationToken ct) =>
        await ProjectShared(Shared().Where(c => c.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw ApiException.NotFound("Kategori bulunamadı.");

    public async Task<CategoryResponse> CreateSharedAsync(
        CategoryRequest request, CancellationToken ct)
    {
        var category = new Category();
        await ApplyAsync(category, Shared(), request, ct);

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);

        return await GetSharedAsync(category.Id, ct);
    }

    public async Task<CategoryResponse> UpdateSharedAsync(
        int id, CategoryRequest request, CancellationToken ct)
    {
        await ApplyAsync(await FindSharedAsync(id, ct), Shared(), request, ct);
        await _db.SaveChangesAsync(ct);

        return await GetSharedAsync(id, ct);
    }

    public async Task DeleteSharedAsync(int id, CancellationToken ct)
    {
        _db.Categories.Remove(await FindSharedAsync(id, ct));
        await _db.SaveChangesAsync(ct);
    }

    private IQueryable<Category> Shared() =>
        _db.Categories.Where(c => c.UserId == null);

    private async Task<Category> FindSharedAsync(int id, CancellationToken ct) =>
        await Shared().FirstOrDefaultAsync(c => c.Id == id, ct)
        ?? throw ApiException.NotFound("Kategori bulunamadı.");

    /// <summary>Etkinlik sayısı bütün kullanıcıların toplamıdır.</summary>
    private static IQueryable<CategoryResponse> ProjectShared(IQueryable<Category> categories) =>
        categories.Select(c => new CategoryResponse(
            c.Id, c.Name, c.ColorHex, true, c.Events.Count(e => e.SeriesId == null)));

    // ---------------------------------------------------------------
    // Yardımcılar
    // ---------------------------------------------------------------

    private IQueryable<Category> Visible(int userId) =>
        _db.Categories.Where(c => c.UserId == null || c.UserId == userId);

    private static IQueryable<CategoryResponse> Project(
        IQueryable<Category> categories, int userId) =>
        categories.Select(c => new CategoryResponse(
            c.Id,
            c.Name,
            c.ColorHex,
            c.UserId == null,
            c.Events.Count(e =>
                e.SeriesId == null && e.Calendar.UserId == userId)));

    private async Task<Category> FindOwnAsync(int userId, int id, CancellationToken ct)
    {
        var category = await Visible(userId).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw ApiException.NotFound("Kategori bulunamadı.");

        return category.UserId is null
            ? throw ApiException.Forbidden("Hazır kategoriler değiştirilemez.")
            : category;
    }

    /// <param name="siblings">Aynı adın kullanılamayacağı kategoriler.</param>
    private static async Task ApplyAsync(
        Category category, IQueryable<Category> siblings,
        CategoryRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var foldedName = SearchText.Fold(name);

        if (await siblings.AnyAsync(
            c => c.Id != category.Id &&
                SearchText.Translate(c.Name, SearchText.Letters, SearchText.Replacements)
                    .ToLower() == foldedName, ct))
        {
            throw ApiException.Invalid(
                nameof(request.Name), "Bu adda bir kategori zaten var.");
        }

        category.Name = name;
        category.ColorHex = request.ColorHex.ToUpperInvariant();
    }
}
