using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Takvim.Web.Infrastructure;
using Takvim.Web.Services;

namespace Takvim.Web.Controllers;

/// <summary>
/// Sunucuda hazırlanan ve verisi API'den gelen sayfaların ortak tabanı:
/// işlemin sonucunu bildirir, API hatalarını kullanıcıya açıklar.
/// </summary>
[AutoValidateAntiforgeryToken]
public abstract class ApiPageController : Controller
{
    /// <summary>İşlemi yapar, sonucunu yönlendirilen sayfada bildirir.</summary>
    protected async Task<IActionResult> RunAsync(
        Func<Task> action, string success, IActionResult next)
    {
        try
        {
            await action();
            TempData["Success"] = success;
        }
        catch (ApiRequestException ex) when (ex.StatusCode is
            HttpStatusCode.Conflict or HttpStatusCode.NotFound)
        {
            TempData["Error"] = ex.Message;
        }

        return next;
    }

    /// <summary>
    /// Formu kaydeder. Kaydedilemezse form, yazılanlar kaybolmadan ve hatalar
    /// ilgili alanların altında gösterilerek yeniden açılır.
    /// </summary>
    protected async Task<IActionResult> SaveAsync(
        object form, Func<Task> save, string success, IActionResult next)
    {
        if (!ModelState.IsValid)
            return View(form);

        try
        {
            await save();
            TempData["Success"] = success;
            return next;
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Düzenlenen kayıt bu sırada silinmiş; formun anlamı kalmadı
            TempData["Error"] = ex.Message;
            return next;
        }
        catch (ApiRequestException ex) when (ex.StatusCode is
            HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests)
        {
            foreach (var (field, messages) in ex.Errors)
                ModelState.AddModelError(field, messages[0]);

            if (ex.Errors.Count == 0)
                ModelState.AddModelError("", ex.Message);
        }
        catch (HttpRequestException ex)
        {
            ModelState.AddModelError("", ApiConnectionHandler.Describe(ex, isChange: true));
        }

        return View(form);
    }

    /// <summary>
    /// Sayfa hazırlanırken oluşan API hatalarını karşılar: oturum bittiyse
    /// girişe, yetki alındıysa erişim engeli sayfasına gidilir.
    /// </summary>
    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        IActionResult? result = executed.Exception switch
        {
            ApiRequestException { StatusCode: HttpStatusCode.Unauthorized } ex =>
                await EndSessionAsync(ex.Reason),

            ApiRequestException { StatusCode: HttpStatusCode.Forbidden } =>
                RedirectToAction("AccessDenied", "Account"),

            ApiRequestException ex when ex.StatusCode is
                HttpStatusCode.NotFound or HttpStatusCode.BadRequest =>
                BackToIndex(ex.Message),

            HttpRequestException => View("Unavailable"),

            _ => null
        };

        if (result is not null)
        {
            executed.Result = result;
            executed.ExceptionHandled = true;
        }
    }

    private async Task<IActionResult> EndSessionAsync(string? reason)
    {
        await HttpContext.SignOutAsync("WebCookie");
        return RedirectToAction("Login", "Account", new { reason });
    }

    private RedirectToActionResult BackToIndex(string message)
    {
        TempData["Error"] = message;
        return RedirectToAction("Index");
    }
}
