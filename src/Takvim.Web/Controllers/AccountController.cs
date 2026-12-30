using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Takvim.Web.Infrastructure;
using Takvim.Web.Models;
using Takvim.Web.Services;

namespace Takvim.Web.Controllers;

/// <summary>Kayıt, giriş, çıkış ve kullanıcının kendi hesabı.</summary>
public class AccountController : ApiPageController
{
    private readonly AccountApiClient _api;

    public AccountController(AccountApiClient api)
    {
        _api = api;
    }

    // ---------- Kayıt ve giriş ----------

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterForm());

    [AllowAnonymous, HttpPost]
    public Task<IActionResult> Register(RegisterForm form) => SaveAsync(
        form,
        () => _api.RegisterAsync(form),
        "Hesabın oluşturuldu. Şimdi giriş yapabilirsin.",
        RedirectToAction(nameof(Login)));

    /// <param name="reason">Oturum kendiliğinden kapandıysa nedeni.</param>
    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? reason)
    {
        ViewData["Notice"] = reason switch
        {
            "expired" => "Oturumunun süresi doldu. Yeniden giriş yap.",
            "password" => "Parolan değiştirildiği için oturumun kapatıldı. Yeni parolanla giriş yap.",
            "suspended" => "Hesabın askıya alındığı için oturumun kapatıldı. Yöneticiyle iletişime geç.",
            "removed" => "Hesabın silindiği için oturumun kapatıldı.",
            _ => null
        };

        return View(new LoginForm());
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginForm form, string? returnUrl)
    {
        if (!ModelState.IsValid)
            return View(form);

        try
        {
            await SignInAsync(await _api.LoginAsync(form), form.RememberMe);
        }
        catch (ApiRequestException ex)
        {
            // Hatalı parola, askıya alınmış hesap veya çok fazla deneme
            ModelState.AddModelError("", ex.Message);
            return View(form);
        }
        catch (HttpRequestException ex)
        {
            ModelState.AddModelError("", ApiConnectionHandler.Describe(ex, isChange: false));
            return View(form);
        }

        // Yalnızca site içi adreslere dönülür (açık yönlendirme koruması)
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("WebCookie");
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();

    // ---------- Unutulan parola ----------

    /// <summary>Yöneticinin oluşturduğu bağlantı.</summary>
    [AllowAnonymous, HttpGet]
    public IActionResult ResetPassword(int user, string? code) =>
        View(new ResetPasswordForm { UserId = user, Code = code ?? "" });

    [AllowAnonymous, HttpPost]
    public Task<IActionResult> ResetPassword(ResetPasswordForm form) => SaveAsync(
        form,
        () => _api.ResetPasswordAsync(form),
        "Parolan değiştirildi. Yeni parolanla giriş yapabilirsin.",
        RedirectToAction(nameof(Login)));

    // ---------- Hesabım ----------

    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(await _api.GetCalendarsAsync());

    [HttpGet]
    public IActionResult EditName() =>
        View(new ProfileForm { Name = User.Identity!.Name! });

    [HttpPost]
    public Task<IActionResult> EditName(ProfileForm form) => SaveAsync(
        form,
        () => _api.RenameAsync(form.Name),
        "Adın değiştirildi.",
        RedirectToAction(nameof(Index)));

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordForm());

    [HttpPost]
    public Task<IActionResult> ChangePassword(ChangePasswordForm form) => SaveAsync(
        form,
        async () =>
        {
            var session = await HttpContext.AuthenticateAsync("WebCookie");

            await SignInAsync(
                await _api.ChangePasswordAsync(form),
                session.Properties?.IsPersistent == true);
        },
        "Parolan değiştirildi. Diğer cihazlardaki oturumların kapatıldı.",
        RedirectToAction(nameof(Index)));

    [HttpGet]
    public async Task<IActionResult> Export(int? calendarId)
    {
        var file = await _api.ExportAsync(calendarId);
        return File(file.Content, "text/calendar", file.Name);
    }

    [HttpGet]
    public async Task<IActionResult> Delete() => View(await PrepareDeleteAsync());

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteAccountForm form)
    {
        await PrepareDeleteAsync();

        return await SaveAsync(
            form,
            async () =>
            {
                await _api.DeleteAsync(form.Password);
                await HttpContext.SignOutAsync("WebCookie");
            },
            "Hesabın ve bütün verilerin silindi.",
            RedirectToAction(nameof(Login)));
    }

    /// <summary>Silmeden önce nelerin gideceği gösterilir.</summary>
    private async Task<DeleteAccountForm> PrepareDeleteAsync()
    {
        ViewData["Calendars"] = await _api.GetCalendarsAsync();
        return new DeleteAccountForm();
    }

    // ---------- Oturum ----------

    /// <summary>
    /// Web oturumunu açar. Çerez, API token'ı ile aynı anda sona erer;
    /// isPersistent değilse tarayıcı kapanınca silinir.
    /// </summary>
    private Task SignInAsync(ApiSession session, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.Id.ToString()),
            new(ClaimTypes.Name, session.Name),
            new(ClaimTypes.Email, session.Email),
            new(ClaimTypes.Role, session.Role),
            new(ApiTokenHandler.TokenClaimType, session.AccessToken)
        };

        return HttpContext.SignInAsync(
            "WebCookie",
            new ClaimsPrincipal(new ClaimsIdentity(claims, "WebCookie")),
            new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                ExpiresUtc = session.ExpiresAtUtc
            });
    }
}
