using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers.Admin;

/// <summary>
/// Herkesin gördüğü hazır kategorilerin yönetimi. Kullanıcıların kişisel
/// kategorileri buradan görülmez.
/// </summary>
[Route("api/admin/categories")]
public class AdminCategoriesController : AdminControllerBase
{
    private readonly CategoryService _categories;

    public AdminCategoriesController(CategoryService categories)
    {
        _categories = categories;
    }

    /// <summary>Hazır kategoriler; etkinlik sayısı bütün kullanıcıların toplamıdır.</summary>
    [HttpGet]
    public async Task<ActionResult<List<CategoryResponse>>> GetAll(CancellationToken ct) =>
        await _categories.ListSharedAsync(ct);

    /// <summary>Tek bir hazır kategori.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> GetById(
        int id, CancellationToken ct) =>
        await _categories.GetSharedAsync(id, ct);

    /// <summary>Bütün kullanıcılara açık yeni kategori ekler.</summary>
    [HttpPost]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryResponse>> Create(
        CategoryRequest request, CancellationToken ct)
    {
        var created = await _categories.CreateSharedAsync(request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Hazır kategoriyi günceller; değişiklik bütün kullanıcılara yansır.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> Update(
        int id, CategoryRequest request, CancellationToken ct) =>
        await _categories.UpdateSharedAsync(id, request, ct);

    /// <summary>Hazır kategoriyi siler. Etkinlikler silinmez, kategorisiz kalır.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _categories.DeleteSharedAsync(id, ct);
        return NoContent();
    }
}
