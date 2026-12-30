using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>Oturum açmış kullanıcının takvimleri.</summary>
[Route("api/calendars")]
public class CalendarsController : ApiControllerBase
{
    private readonly CalendarService _calendars;
    private readonly CalendarExportService _export;

    public CalendarsController(CalendarService calendars, CalendarExportService export)
    {
        _calendars = calendars;
        _export = export;
    }

    /// <summary>Takvimleri etkinlik sayılarıyla listeler; varsayılan takvim en üsttedir.</summary>
    [HttpGet]
    public async Task<ActionResult<List<CalendarResponse>>> GetAll(CancellationToken ct) =>
        await _calendars.ListAsync(UserId, ct);

    /// <summary>Tek bir takvimi getirir.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CalendarResponse>> GetById(
        int id, CancellationToken ct) =>
        await _calendars.GetAsync(UserId, id, ct);

    /// <summary>
    /// Takvimleri iCalendar (.ics) dosyası olarak indirir. Dosya Google Takvim,
    /// Outlook ve telefon takvimlerine aktarılabilir.
    /// </summary>
    /// <param name="calendarId">Verilmezse bütün takvimler tek dosyada toplanır.</param>
    /// <param name="ct"></param>
    [HttpGet("export")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "text/calendar")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Export(int? calendarId, CancellationToken ct)
    {
        var file = await _export.ExportAsync(UserId, calendarId, ct);
        return File(file.Content, "text/calendar; charset=utf-8", file.Name);
    }

    /// <summary>Yeni bir takvim oluşturur.</summary>
    [HttpPost]
    [ProducesResponseType<CalendarResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CalendarResponse>> Create(
        CalendarRequest request, CancellationToken ct)
    {
        var created = await _calendars.CreateAsync(UserId, request, ct);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Takvimin adını, rengini, görünürlüğünü veya varsayılan durumunu günceller.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CalendarResponse>> Update(
        int id, CalendarRequest request, CancellationToken ct) =>
        await _calendars.UpdateAsync(UserId, id, request, ct);

    /// <summary>Bir takvimi siler. Varsayılan takvim silinemez.</summary>
    /// <param name="id">Silinecek takvim.</param>
    /// <param name="moveTo">
    /// Etkinliklerin taşınacağı takvim. Verilmezse etkinlikler de silinir.
    /// </param>
    /// <param name="ct"></param>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, int? moveTo, CancellationToken ct)
    {
        await _calendars.DeleteAsync(UserId, id, moveTo, ct);
        return NoContent();
    }
}
