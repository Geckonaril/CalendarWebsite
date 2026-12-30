using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>
/// Etkinlik hatırlatıcıları. Zaman, etkinliğin başlangıcına göre tutulur;
/// bir serinin hatırlatıcısı bütün tekrarlarında geçerlidir.
/// </summary>
[Route("api")]
public class RemindersController : ApiControllerBase
{
    private readonly ReminderService _reminders;

    public RemindersController(ReminderService reminders)
    {
        _reminders = reminders;
    }

    /// <summary>Aralıkta gerçekleşecek hatırlatmaları kesin zamanlarıyla listeler.</summary>
    /// <param name="from">Aralığın başlangıcı (UTC). Boşsa şu an.</param>
    /// <param name="to">Aralığın bitişi (UTC, hariç). Boşsa 30 gün sonrası.</param>
    /// <param name="ct"></param>
    [HttpGet("reminders")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ReminderOccurrenceResponse>>> GetAll(
        DateTime? from, DateTime? to, CancellationToken ct) =>
        await _reminders.ListAsync(UserId, from, to, ct);

    /// <summary>Tek bir hatırlatıcıyı getirir.</summary>
    [HttpGet("reminders/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReminderResponse>> GetById(
        int id, CancellationToken ct) =>
        await _reminders.GetAsync(UserId, id, ct);

    /// <summary>Hatırlatıcının zamanını değiştirir, açar veya kapatır.</summary>
    [HttpPut("reminders/{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReminderResponse>> Update(
        int id, ReminderRequest request, CancellationToken ct) =>
        await _reminders.UpdateAsync(UserId, id, request, ct);

    /// <summary>Hatırlatıcıyı siler.</summary>
    [HttpDelete("reminders/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _reminders.DeleteAsync(UserId, id, ct);
        return NoContent();
    }

    /// <summary>Etkinliğin hatırlatıcılarını listeler.</summary>
    [HttpGet("events/{eventId:int}/reminders")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ReminderResponse>>> GetForEvent(
        int eventId, CancellationToken ct) =>
        await _reminders.ListForEventAsync(UserId, eventId, ct);

    /// <summary>Etkinliğe hatırlatıcı ekler (en fazla beş).</summary>
    [HttpPost("events/{eventId:int}/reminders")]
    [ProducesResponseType<ReminderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReminderResponse>> Create(
        int eventId, ReminderRequest request, CancellationToken ct)
    {
        var created = await _reminders.CreateAsync(UserId, eventId, request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
