using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Takvim.Api.Contracts;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers;

/// <summary>Kayıt, giriş ve oturumdaki kullanıcının kendi hesabı.</summary>
[Route("api/account")]
public class AccountController : ApiControllerBase
{
    private readonly AccountService _accounts;

    public AccountController(AccountService accounts)
    {
        _accounts = accounts;
    }

    /// <summary>Yeni kullanıcı kaydı oluşturur.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(
        RegisterRequest request, CancellationToken ct)
    {
        await _accounts.RegisterAsync(request, ct);
        return NoContent();
    }

    /// <summary>Giriş yapar; yanıttaki accessToken diğer isteklerde kullanılır.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request) =>
        await _accounts.LoginAsync(request);

    /// <summary>
    /// Oturumdaki kullanıcının güncel bilgisi. Web uygulaması, sayfa
    /// açılırken rolün değişip değişmediğini buradan öğrenir.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserResponse>> Me() =>
        ToResponse(await _accounts.GetAsync(UserId));

    /// <summary>Kullanıcının adını değiştirir.</summary>
    [HttpPut("me")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CurrentUserResponse>> UpdateProfile(ProfileRequest request) =>
        ToResponse(await _accounts.RenameAsync(UserId, request.Name));

    /// <summary>
    /// Parolayı değiştirir ve daha önce verilmiş bütün token'ları geçersiz
    /// kılar. İşlemi yapan oturum yanıttaki yeni token ile sürer.
    /// </summary>
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> ChangePassword(ChangePasswordRequest request)
    {
        // Yeni token eskisiyle aynı anda sona erer; oturumun süresi uzamaz
        var expires = long.Parse(User.FindFirst(JwtRegisteredClaimNames.Exp)!.Value);

        return await _accounts.ChangePasswordAsync(
            UserId, request, DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime);
    }

    /// <summary>Yöneticinin verdiği tek kullanımlık kodla yeni parola belirler.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("password-reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        await _accounts.ResetPasswordAsync(request);
        return NoContent();
    }

    /// <summary>
    /// Kullanıcının kendi hesabını bütün verileriyle kalıcı olarak siler.
    /// Yönetici hesabı silinemez; önce yetkisi alınmalıdır.
    /// </summary>
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [HttpPost("delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Delete(
        DeleteAccountRequest request, CancellationToken ct)
    {
        await _accounts.DeleteAsync(UserId, request.Password, ct);
        return NoContent();
    }

    // Rol, SessionEvents'in veritabanından yenilediği oturumdan okunur
    private CurrentUserResponse ToResponse(AppUser user) => new(
        user.Id, user.Name, user.Email ?? "",
        User.IsInRole(Roles.Admin) ? Roles.Admin : Roles.User);
}
