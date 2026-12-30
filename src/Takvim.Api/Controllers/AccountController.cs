
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Models;
using Takvim.Api.Services;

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

[ApiController]
[Route("api/account")]
public class AccountController : ControllerBase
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

    [HttpPost("register")]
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
            user, "User");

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

    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        LoginRequest request)
    {
        var user = await _users.FindByEmailAsync(
            request.Email);

        if (user is null)
        {
            return Unauthorized(new
            {
                message = "E-posta veya parola hatalı."
            });
        }

        var result = await _signIn.CheckPasswordSignInAsync(
            user, request.Password, lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                message = "Giriş başarısız. Bilgilerinizi kontrol edin."
            });
        }

        var roles = await _users.GetRolesAsync(user);
        var token = _tokens.Create(user, roles);

        // Admin rolü varsa öncelikli olarak döndürülür.
        var primaryRole = roles.Contains("Admin")
            ? "Admin"
            : roles.FirstOrDefault() ?? "User";

        return Ok(new LoginResponse(
            user.Id,
            user.Name,
            user.Email ?? "",
            primaryRole,
            token.Token,
            token.ExpiresAtUtc
        ));
    }
}
