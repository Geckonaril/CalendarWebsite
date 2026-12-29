using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>
/// Oturum açmış kullanıcının etkinlikleri. Kullanıcı yalnızca
/// kendi takvimlerindeki etkinliklere erişebilir.
/// </summary>
[Route("api/events")]
public class EventsController : ApiControllerBase
{
    private readonly EventService _events;

    public EventsController(EventService events)
    {
        _events = events;
    }

    /// <summary>Etkinlikleri listeler.</summary>
    /// <remarks>
    /// Tarih aralığı verildiğinde aralıkla kesişen etkinlikler döner ve
    /// tekrarlanan etkinliklerin her tekrarı ayrı bir öğe olur. Aralık
    /// verilmezse seriler tek kayıt olarak döner.
    /// </remarks>
    /// <param name="from">Aralığın başlangıcı (UTC, dahil).</param>
    /// <param name="to">Aralığın bitişi (UTC, hariç).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<EventResponse>>> GetAll(
        DateTime? from, DateTime? to, CancellationToken ct) =>
        await _events.ListAsync(UserId, from, to, ct);

    /// <summary>Tek bir etkinliği getirir.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventResponse>> GetById(
        int id, CancellationToken ct) =>
        await _events.GetAsync(UserId, id, ct);

    /// <summary>Yeni bir etkinlik oluşturur.</summary>
    [HttpPost]
    [ProducesResponseType<EventResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EventResponse>> Create(
        EventRequest request, CancellationToken ct)
    {
        var created = await _events.CreateAsync(UserId, request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Bir etkinliği günceller.</summary>
    /// <param name="id">Etkinliğin kimliği.</param>
    /// <param name="request">Etkinliğin yeni değerleri.</param>
    /// <param name="scope">
    /// Tekrarlanan etkinlikte değişikliğin kapsamı: This, Following veya All.
    /// </param>
    /// <param name="occurrence">
    /// This ve Following için, değişen tekrarın occurrenceStartUtc değeri.
    /// </param>
    /// <param name="ct"></param>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventResponse>> Update(
        int id, EventRequest request,
        RecurrenceScope scope, DateTime? occurrence, CancellationToken ct) =>
        await _events.UpdateAsync(UserId, id, request, scope, occurrence, ct);

    /// <summary>Bir etkinliği siler.</summary>
    /// <param name="id">Etkinliğin kimliği.</param>
    /// <param name="scope">
    /// Tekrarlanan etkinlikte silmenin kapsamı: This, Following veya All.
    /// </param>
    /// <param name="occurrence">
    /// This ve Following için, silinen tekrarın occurrenceStartUtc değeri.
    /// </param>
    /// <param name="ct"></param>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        int id, RecurrenceScope scope, DateTime? occurrence, CancellationToken ct)
    {
        await _events.DeleteAsync(UserId, id, scope, occurrence, ct);
        return NoContent();
    }
}
