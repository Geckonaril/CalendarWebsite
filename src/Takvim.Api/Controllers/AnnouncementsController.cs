using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>Kullanıcılara gösterilen duyurular.</summary>
[Route("api/announcements")]
public class AnnouncementsController : ApiControllerBase
{
    private readonly AnnouncementService _announcements;

    public AnnouncementsController(AnnouncementService announcements)
    {
        _announcements = announcements;
    }

    /// <summary>Süresi dolmamış duyurular, en yenisi önce.</summary>
    [HttpGet]
    public async Task<ActionResult<List<AnnouncementResponse>>> GetAll(CancellationToken ct) =>
        await _announcements.ListAsync(onlyActive: true, ct);
}
