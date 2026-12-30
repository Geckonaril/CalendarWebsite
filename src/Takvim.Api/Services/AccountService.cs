using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

/// <summary>Kayıt, giriş ve kullanıcının kendi hesabında yaptığı işlemler.</summary>
public class AccountService
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signIn;
    private readonly TokenService _tokens;
    private readonly CalendarService _calendars;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        AppDbContext db,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        TokenService tokens,
        CalendarService calendars,
        ILogger<AccountService> logger)
    {
        _db = db;
        _users = users;
        _signIn = signIn;
        _tokens = tokens;
        _calendars = calendars;
        _logger = logger;
    }

    // ---------------------------------------------------------------
    // Kayıt ve giriş
    // ---------------------------------------------------------------

    public async Task RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var user = new AppUser
        {
            Name = request.Name.Trim(),
            UserName = request.Email.Trim(),
            Email = request.Email.Trim()
        };

        // Bir adım başarısız olursa rolsüz veya takvimsiz hesap kalmasın
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        EnsureSucceeded(
            await _users.CreateAsync(user, request.Password), nameof(request.Password));
        EnsureSucceeded(await _users.AddToRoleAsync(user, Roles.User));

        // Yeni kullanıcı ilk girişinde hazır bir takvimle karşılaşsın
        await _calendars.GetDefaultIdAsync(user.Id, ct);

        await transaction.CommitAsync(ct);
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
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

            throw ApiException.Unauthorized(
                "E-posta veya parola hatalı.",
                "Art arda beş hatalı denemeden sonra hesap 10 dakika kilitlenir.");
        }

        // Yalnızca parolasını bilen kullanıcıya söylenir
        if (!user.IsActive)
            throw ApiException.Forbidden("Hesabın askıya alındı. Yöneticiyle iletişime geç.");

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _users.UpdateAsync(user);

        return await CreateSessionAsync(user, _tokens.GetExpiry(request.RememberMe));
    }

    // ---------------------------------------------------------------
    // Hesabım
    // ---------------------------------------------------------------

    public async Task<AppUser> GetAsync(int userId) =>
        await _users.FindByIdAsync(userId.ToString())
        ?? throw ApiException.NotFound("Kullanıcı bulunamadı.");

    public async Task<AppUser> RenameAsync(int userId, string name)
    {
        var user = await GetAsync(userId);

        user.Name = name.Trim();
        EnsureSucceeded(await _users.UpdateAsync(user));

        return user;
    }

    /// <summary>
    /// Identity parola değişince SecurityStamp'i yeniler; eski token'lar bu
    /// değere bağlı olduğu için diğer cihazlardaki oturumlar kapanır.
    /// </summary>
    public async Task<LoginResponse> ChangePasswordAsync(
        int userId, ChangePasswordRequest request, DateTime expiresAtUtc)
    {
        var user = await GetAsync(userId);
        await EnsurePasswordAsync(
            user, request.CurrentPassword, nameof(request.CurrentPassword));

        if (request.NewPassword == request.CurrentPassword)
        {
            throw ApiException.Invalid(
                nameof(request.NewPassword), "Yeni parola eskisinden farklı olmalıdır.");
        }

        EnsureSucceeded(
            await _users.ChangePasswordAsync(
                user, request.CurrentPassword, request.NewPassword),
            nameof(request.NewPassword));

        return await CreateSessionAsync(user, expiresAtUtc);
    }

    public async Task DeleteAsync(int userId, string password, CancellationToken ct)
    {
        var user = await GetAsync(userId);
        await EnsurePasswordAsync(user, password, nameof(DeleteAccountRequest.Password));

        // Son yönetici de kendini silebilseydi sistem yöneticisiz kalırdı
        if (await _users.IsInRoleAsync(user, Roles.Admin))
        {
            throw ApiException.Conflict(
                "Yönetici hesabı silinemez. Önce başka bir yönetici yetkini almalı.");
        }

        // Takvim, etkinlik ve kategorileri veritabanı kendisi siler (cascade)
        _db.Users.Remove(user);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Kullanıcı {UserId} kendi hesabını sildi.", userId);
    }

    // ---------------------------------------------------------------
    // Unutulan parola
    // ---------------------------------------------------------------

    /// <summary>
    /// Tek kullanımlık kod üretir. Kod kullanıcının SecurityStamp'ine bağlıdır:
    /// parola değişince kendiliğinden geçersiz olur, veritabanında tutulmaz.
    /// </summary>
    public async Task<PasswordResetResponse> CreatePasswordResetAsync(int adminId, int userId)
    {
        if (adminId == userId)
            throw ApiException.Conflict("Kendi parolanı Hesabım sayfasından değiştirebilirsin.");

        var user = await GetAsync(userId);
        var expires = DateTime.UtcNow.Add(PasswordReset.Lifetime);
        var token = await _users.GeneratePasswordResetTokenAsync(user);

        _logger.LogInformation(
            "Yönetici {AdminId}, kullanıcı {UserId} için parola sıfırlama kodu oluşturdu.",
            adminId, userId);

        return new PasswordResetResponse(
            userId, WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)), expires);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request)
    {
        // Kullanıcının olmaması da kodun yanlış olmasıyla aynı yanıtı verir
        var user = await _users.FindByIdAsync(request.UserId.ToString())
            ?? throw InvalidCode();

        string token;

        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Code));
        }
        catch (FormatException)
        {
            throw InvalidCode();
        }

        var result = await _users.ResetPasswordAsync(user, token, request.NewPassword);

        if (result.Errors.Any(x => x.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            throw InvalidCode();

        EnsureSucceeded(result, nameof(request.NewPassword));

        // Eski parolasını denerken hesabını kilitlemiş olabilir
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
    }

    // ---------------------------------------------------------------
    // Yardımcılar
    // ---------------------------------------------------------------

    private async Task<LoginResponse> CreateSessionAsync(AppUser user, DateTime expiresAtUtc)
    {
        var roles = await _users.GetRolesAsync(user);

        return new LoginResponse(
            user.Id,
            user.Name,
            user.Email ?? "",
            roles.Contains(Roles.Admin) ? Roles.Admin : Roles.User,
            _tokens.Create(user, roles, expiresAtUtc),
            expiresAtUtc);
    }

    /// <summary>
    /// Açık kalmış bir oturumu ele geçiren biri parolayı deneyerek bulamasın
    /// diye hatalı denemeler girişteki gibi sayılır.
    /// </summary>
    private async Task EnsurePasswordAsync(AppUser user, string password, string field)
    {
        var result = await _signIn.CheckPasswordSignInAsync(
            user, password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            throw ApiException.Invalid(
                field, "Çok fazla hatalı deneme yaptın. 10 dakika sonra tekrar dene.");
        }

        if (!result.Succeeded)
            throw ApiException.Invalid(field, "Parola hatalı.");
    }

    /// <summary>Identity'nin kural hatalarını ilgili form alanına yazar.</summary>
    private static void EnsureSucceeded(IdentityResult result, string passwordField = "Password")
    {
        if (result.Succeeded)
            return;

        var error = result.Errors.First();

        if (error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))
            throw ApiException.Conflict("Hesabın aynı anda başka bir yerden değiştirildi. Tekrar dene.");

        // Eksik olan bütün parola kuralları birlikte söylenir
        throw ApiException.Invalid(
            error.Code.StartsWith("Password") ? passwordField : nameof(RegisterRequest.Email),
            string.Join(' ', result.Errors.Select(x => x.Description).Distinct()));
    }

    private static ApiException InvalidCode() => ApiException.Invalid(
        nameof(ResetPasswordRequest.Code),
        "Bağlantı geçersiz veya süresi dolmuş. Yöneticinden yenisini iste.");
}

public static class PasswordReset
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
}
