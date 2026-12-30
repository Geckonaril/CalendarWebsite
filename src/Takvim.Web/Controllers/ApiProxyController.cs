using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Takvim.Web.Infrastructure;

namespace Takvim.Web.Controllers;

/// <summary>
/// Tarayıcıdaki JavaScript'in isteklerini, oturumdaki JWT'yi ekleyerek
/// Takvim.Api'ye iletir. Adresler API ile aynıdır; token tarayıcı koduna
/// hiç verilmez. Yalnızca aşağıdaki kaynaklara erişilebilir.
/// </summary>
[ApiController]
[AutoValidateAntiforgeryToken]
[Route("api/{resource:regex(^(events|calendars|categories|holidays|reminders|announcements)$)}/{id:int?}")]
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
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Takvim+ API'sinden yanıt alınamadı.");

            return Problem(
                title: ApiConnectionHandler.Describe(
                    ex, isChange: !HttpMethods.IsGet(Request.Method)),
                statusCode: ex.StatusCode == HttpStatusCode.GatewayTimeout
                    ? StatusCodes.Status504GatewayTimeout
                    : StatusCodes.Status503ServiceUnavailable);
        }

        using (response)
        {
            // API token'ı kabul etmiyorsa web oturumunun da anlamı kalmaz.
            // Nedeni yanıttadır; giriş ekranında gösterilir.
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                await HttpContext.SignOutAsync("WebCookie");

            // Yanıt belleğe toplanmadan, geldikçe tarayıcıya aktarılır
            Response.StatusCode = (int)response.StatusCode;
            Response.ContentType = response.Content.Headers.ContentType?.ToString();

            await response.Content.CopyToAsync(Response.Body, ct);
        }

        return new EmptyResult();
    }
}
