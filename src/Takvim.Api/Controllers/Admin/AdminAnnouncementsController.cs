using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers.Admin;

/// <summary>Duyuru yönetimi. Yalnızca yöneticiler erişebilir.</summary>
[Route("api/admin/announcements")]
public class AdminAnnouncementsController : AdminControllerBase
{
    private readonly AnnouncementService _announcements;

    public AdminAnnouncementsController(AnnouncementService announcements)
    {
        _announcements = announcements;
    }

    /// <summary>Süresi dolanlar dahil bütün duyurular.</summary>
    [HttpGet]
    public async Task<ActionResult<List<AnnouncementResponse>>> GetAll(CancellationToken ct) =>
        await _announcements.ListAsync(onlyActive: false, ct);

    /// <summary>Tek bir duyuru.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnnouncementResponse>> GetById(
        int id, CancellationToken ct) =>
        await _announcements.GetAsync(id, ct);

    /// <summary>Bütün kullanıcılara duyuru yayınlar.</summary>
    [HttpPost]
    [ProducesResponseType<AnnouncementResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnnouncementResponse>> Create(
        AnnouncementRequest request, CancellationToken ct)
    {
        var created = await _announcements.CreateAsync(request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Duyuruyu düzenler.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnnouncementResponse>> Update(
        int id, AnnouncementRequest request, CancellationToken ct) =>
        await _announcements.UpdateAsync(id, request, ct);

    /// <summary>Duyuruyu kaldırır.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _announcements.DeleteAsync(id, ct);
        return NoContent();
    }
}
