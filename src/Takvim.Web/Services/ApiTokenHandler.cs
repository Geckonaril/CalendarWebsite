using System.Net.Http.Headers;

namespace Takvim.Web.Services;

/// <summary>
/// Oturum çerezinde saklanan API erişim token'ını TakvimApi isteklerine
/// "Authorization: Bearer" olarak, kullanıcının IP adresini de
/// "X-Forwarded-For" olarak ekler (API deneme sınırını buna göre uygular).
/// </summary>
public class ApiTokenHandler : DelegatingHandler
{
    public const string TokenClaimType = "api_access_token";

    private readonly IHttpContextAccessor _httpContext;

    public ApiTokenHandler(IHttpContextAccessor httpContext)
    {
        _httpContext = httpContext;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = _httpContext.HttpContext?.User
            .FindFirst(TokenClaimType)?.Value;

        if (!string.IsNullOrEmpty(token) &&
            request.Headers.Authorization is null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        if (_httpContext.HttpContext?.Connection.RemoteIpAddress is { } address)
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", address.ToString());

        return base.SendAsync(request, cancellationToken);
    }
}
