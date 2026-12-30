using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Takvim.Web.Services;

namespace Takvim.Web.Controllers;

public class RegisterForm
{
    [Required(ErrorMessage = "Adını gir.")]
    [StringLength(100, ErrorMessage = "Ad en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "E-posta adresini gir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi gir.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Bir parola belirle.")]
    [MinLength(8, ErrorMessage = "Parola en az 8 karakter olmalı.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Parolanı tekrar gir.")]
    [Compare(nameof(Password), ErrorMessage = "Parolalar aynı değil.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginForm
{
    [Required(ErrorMessage = "E-posta adresini gir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi gir.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parolanı gir.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public record ApiUser(
    int Id,
    string Name,
    string Email,
    string Role,
    string AccessToken,
    DateTime ExpiresAtUtc);

public class AccountController : Controller
{
    private const string ApiUnavailable =
        "Sunucuya şu anda ulaşılamıyor. Biraz sonra tekrar dene.";

    private readonly IHttpClientFactory _http;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        IHttpClientFactory http,
        ILogger<AccountController> logger)
    {
        _http = http;
        _logger = logger;
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterForm());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterForm form)
    {
        if (!ModelState.IsValid)
            return View(form);

        var client = _http.CreateClient("TakvimApi");

        try
        {
            var response = await client.PostAsJsonAsync(
                "/api/account/register",
                new { form.Name, form.Email, form.Password });

            if (!response.IsSuccessStatusCode)
            {
                foreach (var error in await ReadErrorsAsync(response))
                    ModelState.AddModelError("", error);

                return View(form);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Kayıt sırasında API'ye bağlanılamadı.");
            ModelState.AddModelError("", ApiUnavailable);
            return View(form);
        }

        TempData["Success"] = "Hesabın oluşturuldu. Şimdi giriş yapabilirsin.";
        return RedirectToAction(nameof(Login));
    }

    /// <param name="reason">Oturum kendiliğinden kapandıysa nedeni.</param>
    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? reason)
    {
        ViewData["Notice"] = reason switch
        {
            "expired" => "Oturumunun süresi doldu. Yeniden giriş yap.",
            "suspended" => "Hesabın askıya alındığı için oturumun kapatıldı. Yöneticiyle iletişime geç.",
            "removed" => "Hesabın silindiği için oturumun kapatıldı.",
            _ => null
        };

        return View(new LoginForm());
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginForm form, string? returnUrl)
    {
        if (!ModelState.IsValid)
            return View(form);

        var client = _http.CreateClient("TakvimApi");
        ApiUser? user;

        try
        {
            var response = await client.PostAsJsonAsync(
                "/api/account/login",
                new { form.Email, form.Password });

            if (!response.IsSuccessStatusCode)
            {
                // Hatalı parola, askıya alınmış hesap veya çok fazla deneme
                var problem = await ApiProblem.ReadAsync(response);
                ModelState.AddModelError("", problem?.Title ?? ApiUnavailable);
                return View(form);
            }

            user = await response.Content
                .ReadFromJsonAsync<ApiUser>();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Giriş sırasında API'ye bağlanılamadı.");
            ModelState.AddModelError("", ApiUnavailable);
            return View(form);
        }

        if (user is null || string.IsNullOrEmpty(user.AccessToken))
        {
            ModelState.AddModelError("", ApiUnavailable);
            return View(form);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new(ApiTokenHandler.TokenClaimType, user.AccessToken)
        };

        var identity = new ClaimsIdentity(claims, "WebCookie");

        // Web oturumu, API token'ı ile aynı anda sona erer.
        await HttpContext.SignInAsync(
            "WebCookie",
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                ExpiresUtc = user.ExpiresAtUtc
            });

        // Yalnızca site içi adreslere dönülür (açık yönlendirme koruması)
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("WebCookie");
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();

    /// <summary>
    /// API'nin hata yanıtındaki mesajları okur. "errors" alanı düz bir liste
    /// veya alan adına göre gruplanmış (ValidationProblemDetails) olabilir.
    /// </summary>
    private async Task<List<string>> ReadErrorsAsync(HttpResponseMessage response)
    {
        var messages = new List<string>();

        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            if (body.TryGetProperty("errors", out var errors))
            {
                var items = errors.ValueKind == JsonValueKind.Object
                    ? errors.EnumerateObject().SelectMany(x => x.Value.EnumerateArray())
                    : errors.EnumerateArray();

                messages.AddRange(items.Select(x => x.GetString()!));
            }
            else if (body.TryGetProperty("title", out var title))
            {
                messages.Add(title.GetString()!);
            }
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex,
                "Kayıt yanıtı okunamadı ({StatusCode}).", (int)response.StatusCode);
        }

        if (messages.Count == 0)
            messages.Add("Kayıt tamamlanamadı. Biraz sonra tekrar dene.");

        return messages;
    }
}
