using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Takvim.Api.Data;

namespace Takvim.Api.Infrastructure;

/// <summary>
/// JWT doğrulamasını veritabanındaki güncel hesapla tamamlar.
///
/// Token saatlerce geçerlidir ve içindeki rol, verildiği ana aittir. Her
/// istekte hesabın hâlâ var ve açık olduğu denetlenir, roller yenilenir;
/// böylece yetkisi alınan veya askıya alınan kullanıcının erişimi, token
/// süresinin dolması beklenmeden kesilir.
/// </summary>
public class SessionEvents : JwtBearerEvents
{
    private readonly AppDbContext _db;

    public SessionEvents(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Oturumun neden geçersiz olduğu; giriş ekranında gösterilir.</summary>
    private sealed class SessionRejectedException(string reason, string message)
        : Exception(message)
    {
        public string Reason { get; } = reason;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var identity = (ClaimsIdentity)context.Principal!.Identity!;

        if (!int.TryParse(
            identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
        {
            context.Fail("Token'da kullanıcı bilgisi yok.");
            return;
        }

        var account = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.IsActive,
                Roles = _db.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
                    .ToList()
            })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (account is null)
        {
            context.Fail(new SessionRejectedException(
                "removed", "Bu hesap artık yok."));
            return;
        }

        if (!account.IsActive)
        {
            context.Fail(new SessionRejectedException(
                "suspended", "Hesabın askıya alındı."));
            return;
        }

        foreach (var claim in identity.FindAll(identity.RoleClaimType).ToList())
            identity.RemoveClaim(claim);

        identity.AddClaims(account.Roles.Select(
            role => new Claim(identity.RoleClaimType, role)));
    }

    /// <summary>401: token yok, süresi dolmuş veya oturum kapatılmış.</summary>
    public override Task Challenge(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;

        var rejection = context.AuthenticateFailure as SessionRejectedException;

        return WriteAsync(
            context.HttpContext,
            StatusCodes.Status401Unauthorized,
            rejection?.Message ?? "Oturum açman gerekiyor.",
            rejection?.Reason ?? "expired");
    }

    /// <summary>403: oturum geçerli ama rol yetersiz.</summary>
    public override Task Forbidden(ForbiddenContext context) =>
        WriteAsync(
            context.HttpContext,
            StatusCodes.Status403Forbidden,
            "Bu işlem için yönetici yetkisi gerekiyor.",
            "forbidden");

    private static Task WriteAsync(
        HttpContext context, int statusCode, string title, string reason)
    {
        context.Response.StatusCode = statusCode;

        return context.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Extensions = { ["reason"] = reason }
            },
            options: null,
            contentType: "application/problem+json");
    }
}
