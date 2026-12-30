using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Takvim.Web.Controllers;

/// <summary>
/// Tarayıcıdaki JavaScript'in isteklerini, oturumdaki JWT'yi ekleyerek
/// Takvim.Api'ye iletir. Adresler API ile aynıdır; token tarayıcı koduna
/// hiç verilmez. Yalnızca aşağıdaki kaynaklara erişilebilir.
/// </summary>
[ApiController]
[Authorize]
[AutoValidateAntiforgeryToken]
[Route("api/{resource:regex(^(events|calendars|categories|holidays|reminders)$)}/{id:int?}")]
[Route("api/events/search")]
public class ApiProxyController : ControllerBase
{
    private readonly IHttpClientFactory _http;
    private readonly ILogger<ApiProxyController> _logger;

    public ApiProxyController(
        IHttpClientFactory http,
        ILogger<ApiProxyController> logger)
    {
        _http = http;
        _logger = logger;
    }

    [HttpGet, HttpPost, HttpPut, HttpDelete]
    public async Task<IActionResult> Forward(CancellationToken ct)
    {
        // Yol yukarıdaki kalıplardan birine uyduğu için olduğu gibi iletilebilir
        using var request = new HttpRequestMessage(
            new HttpMethod(Request.Method), Request.Path + Request.QueryString);

        if (Request.ContentLength > 0)
        {
            request.Content = new StreamContent(Request.Body);
            request.Content.Headers.ContentType =
                new MediaTypeHeaderValue("application/json");
        }

        HttpResponseMessage response;

        try
        {
            response = await _http
                .CreateClient("TakvimApi")
                .SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Takvim+ API'sine bağlanılamadı.");

            return Problem(
                title: "Sunucuya şu anda ulaşılamıyor. Biraz sonra tekrar dene.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using (response)
        {
            // API token'ı kabul etmiyorsa web oturumunun da anlamı kalmaz
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await HttpContext.SignOutAsync("WebCookie");
                return Unauthorized();
            }

            var body = await response.Content.ReadAsStringAsync(ct);

            return body.Length == 0
                ? StatusCode((int)response.StatusCode)
                : new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    Content = body,
                    ContentType = response.Content.Headers.ContentType?.ToString()
                };
        }
    }
}
