using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.WebUtilities;
using Takvim.Web.Controllers;

namespace Takvim.Web.Services;

/// <summary>
/// Çerezdeki rol, giriş anına aittir. Her sayfa açılışında API'ye sorularak
/// güncellenir; hesap silindiyse veya askıya alındıysa oturum kapanır.
/// </summary>
public class SessionCookieEvents : CookieAuthenticationEvents
{
    private const string ReasonKey = "session-end-reason";

    private readonly IHttpClientFactory _http;
    private readonly ILogger<SessionCookieEvents> _logger;

    public SessionCookieEvents(
        IHttpClientFactory http, ILogger<SessionCookieEvents> logger)
    {
        _http = http;
        _logger = logger;
    }

    private record CurrentUser(int Id, string Name, string Email, string Role);

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        // Stil ve betik dosyalarında gereksizdir; takvimin isteklerini de
        // API zaten kendisi denetler
        var action = context.HttpContext.GetEndpoint()?.Metadata
            .GetMetadata<ControllerActionDescriptor>();

        if (action is null || action.ControllerTypeInfo == typeof(ApiProxyController))
            return;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/account/me");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", context.Principal?.FindFirstValue(ApiTokenHandler.TokenClaimType));

        try
        {
            using var response = await _http.CreateClient("TakvimApi")
                .SendAsync(request, context.HttpContext.RequestAborted);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                var problem = await ApiProblem.ReadAsync(response);

                context.HttpContext.Items[ReasonKey] = problem?.Reason;
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
            }
            else if (response.IsSuccessStatusCode)
            {
                Update(context, (await response.Content.ReadFromJsonAsync<CurrentUser>())!);
            }
        }
        catch (HttpRequestException ex)
        {
            // API kapalıyken kullanıcı oturumunu kaybetmesin
            _logger.LogWarning(ex, "Oturum denetlenemedi, API'ye ulaşılamıyor.");
        }
    }

    private static void Update(CookieValidatePrincipalContext context, CurrentUser user)
    {
        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        var isSame = identity.HasClaim(ClaimTypes.Role, user.Role) &&
            identity.HasClaim(ClaimTypes.Name, user.Name);

        if (isSame)
            return;

        var claims = identity.Claims
            .Where(x => x.Type is not (ClaimTypes.Role or ClaimTypes.Name))
            .Append(new Claim(ClaimTypes.Role, user.Role))
            .Append(new Claim(ClaimTypes.Name, user.Name));

        context.ReplacePrincipal(new ClaimsPrincipal(
            new ClaimsIdentity(claims, identity.AuthenticationType)));
        context.ShouldRenew = true;
    }

    /// <summary>Oturum kapandıysa nedeni giriş ekranında gösterilir.</summary>
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (context.HttpContext.Items[ReasonKey] is string reason)
        {
            context.RedirectUri = QueryHelpers.AddQueryString(
                context.RedirectUri, "reason", reason);
        }

        return base.RedirectToLogin(context);
    }
}
