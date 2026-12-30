
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Takvim.Api.Controllers;

public record RegisterRequest(
    [Required(ErrorMessage = "Ad soyad zorunludur."),
     StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    string Name,
    [Required(ErrorMessage = "E-posta adresi zorunludur."),
     EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yaz.")]
    string Email,
    [Required(ErrorMessage = "Parola zorunludur.")]
    string Password
);

public record LoginRequest(
    [Required(ErrorMessage = "E-posta adresi zorunludur."),
     EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yaz.")]
    string Email,
    [Required(ErrorMessage = "Parola zorunludur.")]
    string Password
);

public record LoginResponse(
    int Id,
    string Name,
    string Email,
    string Role,
    string AccessToken,
    DateTime ExpiresAtUtc
);

public record CurrentUserResponse(
    int Id,
    string Name,
    string Email,
    string Role
);

/// <summary>Kayıt, giriş ve oturumdaki kullanıcının bilgisi.</summary>
[Route("api/account")]
public class AccountController : ApiControllerBase
{
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signIn;
    private readonly TokenService _tokens;
    private readonly CalendarService _calendars;

    public AccountController(
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        TokenService tokens,
        CalendarService calendars)
    {
        _users = users;
        _signIn = signIn;
        _tokens = tokens;
        _calendars = calendars;
    }

    /// <summary>
    /// Oturumdaki kullanıcının güncel bilgisi. Web uygulaması, sayfa
    /// açılırken rolün değişip değişmediğini buradan öğrenir.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserResponse>> Me()
    {
        var user = (await _users.FindByIdAsync(UserId.ToString()))!;

        return new CurrentUserResponse(
            user.Id, user.Name, user.Email ?? "",
            User.IsInRole(Roles.Admin) ? Roles.Admin : Roles.User);
    }

    /// <summary>Yeni kullanıcı kaydı oluşturur.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(
        RegisterRequest request, CancellationToken ct)
    {
        var user = new AppUser
        {
            Name = request.Name.Trim(),
            UserName = request.Email.Trim(),
            Email = request.Email.Trim()
        };

        var result = await _users.CreateAsync(
            user, request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                errors = result.Errors
                    .Select(x => x.Description)
                    .Distinct()
            });
        }

        var roleResult = await _users.AddToRoleAsync(
            user, Roles.User);

        if (!roleResult.Succeeded)
        {
            return StatusCode(500, new
            {
                message = "Kullanıcı rolü atanamadı."
            });
        }

        // Yeni kullanıcı ilk girişinde hazır bir takvimle karşılaşsın
        await _calendars.GetDefaultIdAsync(user.Id, ct);

        return Ok(new { message = "Kayıt başarılı." });
    }

    /// <summary>Giriş yapar; yanıttaki accessToken diğer isteklerde kullanılır.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _users.FindByEmailAsync(request.Email.Trim());
        var result = user is null
            ? SignInResult.Failed
            : await _signIn.CheckPasswordSignInAsync(
                user, request.Password, lockoutOnFailure: true);

        // Hesabın var olup olmadığı ve kilitlendiği yanıttan anlaşılmamalıdır
        if (user is null || !result.Succeeded)
        {
            // Parola denetlenmediyse yanıt çok daha hızlı döner ve bu fark
            // kayıtlı adresleri ele verir; süre aynı hesaplamayla eşitlenir
            if (user is null || result.IsLockedOut)
                _users.PasswordHasher.HashPassword(new AppUser(), request.Password);

            return Problem(
                title: "E-posta veya parola hatalı.",
                detail: "Art arda beş hatalı denemeden sonra hesap 10 dakika kilitlenir.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        // Yalnızca parolasını bilen kullanıcıya söylenir
        if (!user.IsActive)
        {
            return Problem(
                title: "Hesabın askıya alındı. Yöneticiyle iletişime geç.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _users.UpdateAsync(user);

        var roles = await _users.GetRolesAsync(user);
        var token = _tokens.Create(user, roles);

        return Ok(new LoginResponse(
            user.Id,
            user.Name,
            user.Email ?? "",
            roles.Contains(Roles.Admin) ? Roles.Admin : Roles.User,
            token.Token,
            token.ExpiresAtUtc
        ));
    }
}
