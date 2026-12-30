using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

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
            return ConnectionProblem(ex);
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

    private ObjectResult ConnectionProblem(HttpRequestException ex)
    {
        if (ex.StatusCode != HttpStatusCode.GatewayTimeout)
        {
            return Problem(
                title: "Sunucuya şu anda ulaşılamıyor. Biraz sonra tekrar dene.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        // Yanıtı gelmeyen kayıt yapılmış olabilir; kullanıcı ikinci kez eklemesin
        return Problem(
            title: HttpMethods.IsGet(Request.Method)
                ? "Sunucu zamanında yanıt vermedi. Biraz sonra tekrar dene."
                : "Sunucu zamanında yanıt vermedi. Değişiklik kaydedilmiş olabilir, takvimi kontrol et.",
            statusCode: StatusCodes.Status504GatewayTimeout);
    }
}
