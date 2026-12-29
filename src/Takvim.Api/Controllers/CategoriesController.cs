using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>
/// Etkinlik kategorileri: herkese açık hazır kategoriler ve
/// kullanıcının kendi oluşturdukları.
/// </summary>
[Route("api/categories")]
public class CategoriesController : ApiControllerBase
{
    private readonly CategoryService _categories;

    public CategoriesController(CategoryService categories)
    {
        _categories = categories;
    }

    /// <summary>Hazır kategorileri ve kullanıcının kategorilerini listeler.</summary>
    [HttpGet]
    public async Task<ActionResult<List<CategoryResponse>>> GetAll(CancellationToken ct) =>
        await _categories.ListAsync(UserId, ct);

    /// <summary>Tek bir kategoriyi getirir.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> GetById(
        int id, CancellationToken ct) =>
        await _categories.GetAsync(UserId, id, ct);

    /// <summary>Kullanıcıya özel bir kategori oluşturur.</summary>
    [HttpPost]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryResponse>> Create(
        CategoryRequest request, CancellationToken ct)
    {
        var created = await _categories.CreateAsync(UserId, request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Kullanıcının kendi kategorisini günceller. Hazır kategoriler değiştirilemez.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> Update(
        int id, CategoryRequest request, CancellationToken ct) =>
        await _categories.UpdateAsync(UserId, id, request, ct);

    /// <summary>
    /// Kullanıcının kendi kategorisini siler. Etkinlikler silinmez, kategorisiz kalır.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _categories.DeleteAsync(UserId, id, ct);
        return NoContent();
    }
}
