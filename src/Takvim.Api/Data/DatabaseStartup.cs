using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Takvim.Api.Models;

namespace Takvim.Api.Data;

/// <summary>API açılırken veritabanını denetler, rolleri ve ilk yöneticiyi hazırlar.</summary>
public static class DatabaseStartup
{
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        await EnsureMigratedAsync(services.GetRequiredService<AppDbContext>());
        await EnsureRolesAsync(services.GetRequiredService<RoleManager<IdentityRole<int>>>());
        await EnsureAdminAsync(
            services.GetRequiredService<UserManager<AppUser>>(),
            app.Configuration, app.Logger);
    }

    /// <summary>
    /// Güncellenmemiş veritabanıyla açılıp her istekte hata vermek yerine
    /// ne yapılması gerektiğini baştan söyler.
    /// </summary>
    private static async Task EnsureMigratedAsync(AppDbContext db)
    {
        List<string> pending;

        try
        {
            pending = [.. await db.Database.GetPendingMigrationsAsync()];
        }
        catch (NpgsqlException ex)
        {
            throw new InvalidOperationException(
                "Veritabanına bağlanılamadı. PostgreSQL'in çalıştığını ve " +
                "ConnectionStrings:DefaultConnection ayarındaki parolayı kontrol edin. " +
                $"PostgreSQL'in yanıtı: {ex.Message}", ex);
        }

        if (pending.Count > 0)
        {
            throw new InvalidOperationException(
                "Veritabanı güncel değil. Deponun ana klasöründe " +
                "'dotnet ef database update --project src/Takvim.Api' komutunu " +
                "çalıştırın. Bekleyenler: " + string.Join(", ", pending));
        }
    }

    private static async Task EnsureRolesAsync(RoleManager<IdentityRole<int>> roles)
    {
        foreach (var role in new[] { Roles.Admin, Roles.User })
        {
            if (!await roles.RoleExistsAsync(role))
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole<int>(role)));
        }
    }

    /// <summary>
    /// Hiç yönetici yoksa AdminSeed ayarlarındaki hesabı oluşturur. Sonraki
    /// yöneticiler panelden atanır; paneldeki değişiklikler geri alınmaz.
    /// </summary>
    private static async Task EnsureAdminAsync(
        UserManager<AppUser> users, IConfiguration configuration, ILogger logger)
    {
        var email = configuration["AdminSeed:Email"];
        var password = configuration["AdminSeed:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) ||
            (await users.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
        {
            return;
        }

        if (await users.FindByEmailAsync(email) is not null)
        {
            // Kayıtlı bir hesabın yetkisi kendiliğinden yükseltilmez
            logger.LogWarning(
                "AdminSeed:Email kayıtlı bir kullanıcıya ait; yönetici oluşturulmadı.");
            return;
        }

        var admin = new AppUser
        {
            Name = "Takvim+ Yöneticisi",
            UserName = email,
            Email = email,
            EmailConfirmed = true
        };

        EnsureSucceeded(await users.CreateAsync(admin, password));
        EnsureSucceeded(await users.AddToRoleAsync(admin, Roles.Admin));
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Başlangıç verisi hazırlanamadı: " +
                string.Join(", ", result.Errors.Select(x => x.Description)));
        }
    }
}
