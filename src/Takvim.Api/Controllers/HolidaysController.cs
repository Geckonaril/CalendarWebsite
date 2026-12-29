using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Infrastructure;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>Türkiye'deki resmî tatiller.</summary>
[Route("api/holidays")]
public class HolidaysController : ApiControllerBase
{
    /// <summary>Verilen aralıktaki resmî tatilleri listeler.</summary>
    /// <param name="from">İlk gün (dahil), ör. 2026-01-01.</param>
    /// <param name="to">Son gün (hariç), ör. 2027-01-01.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<List<HolidayResponse>> GetAll(DateOnly from, DateOnly to)
    {
        if (to <= from || to.DayNumber - from.DayNumber > 1100)
        {
            throw ApiException.Invalid(nameof(to),
                "Bitiş, başlangıçtan sonra ve en fazla üç yıl ileride olmalıdır.");
        }

        return TurkishHolidays.GetBetween(from, to);
    }
}
