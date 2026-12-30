using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Takvim.Api.Models;

namespace Takvim.Api.Services;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "Takvim.Api";

    public string Audience { get; set; } = "Takvim.Web";

    /// <summary>HS256 imzalama anahtarı (en az 32 karakter).</summary>
    public string Key { get; set; } = string.Empty;

    public int ExpiresMinutes { get; set; } = 480;

    /// <summary>"Beni hatırla" seçilen oturumun süresi (gün).</summary>
    public int RememberDays { get; set; } = 30;

    public SymmetricSecurityKey GetSigningKey() =>
        new(Encoding.UTF8.GetBytes(Key));
}

public class TokenService
{
    /// <summary>Token'ın hangi parolayla alındığını gösteren claim.</summary>
    public const string StampClaim = "stamp";

    private readonly JwtOptions _options;

    public TokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public DateTime GetExpiry(bool rememberMe) => rememberMe
        ? DateTime.UtcNow.AddDays(_options.RememberDays)
        : DateTime.UtcNow.AddMinutes(_options.ExpiresMinutes);

    /// <summary>
    /// Kullanıcının SecurityStamp'inin özeti. Parola değişince bu değer de
    /// değişir ve <see cref="Infrastructure.SessionEvents"/> eski token'ları reddeder.
    /// </summary>
    public static string GetStamp(string? securityStamp) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(securityStamp ?? "")))[..16];

    public string Create(AppUser user, IEnumerable<string> roles, DateTime expiresAtUtc)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Name, user.Name),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(StampClaim, GetStamp(user.SecurityStamp))
        };

        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: new SigningCredentials(
                _options.GetSigningKey(),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
