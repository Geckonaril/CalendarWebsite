using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>
/// Kim neye erişebilir. Adresler OpenAPI belgesinden okunduğu için yeni
/// eklenen bir uç nokta da kendiliğinden denetlenir.
/// </summary>
public class AccessControlTests(TestApp app) : IClassFixture<TestApp>
{
    private static readonly string[] PublicEndpoints =
    [
        "GET /api/health/database",
        "POST /api/account/login",
        "POST /api/account/password-reset",
        "POST /api/account/register"
    ];

    private async Task<List<(string Method, string Path)>> ReadEndpointsAsync()
    {
        using var http = app.Api.CreateClient();
        var document = await http.GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        return document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject()
                .Select(method => (method.Name.ToUpperInvariant(), path.Name)))
            .ToList();
    }

    private static HttpRequestMessage CreateRequest(string method, string path) =>
        new(new HttpMethod(method), path.Replace("{id}", "1").Replace("{eventId}", "1"))
        {
            Content = method is "POST" or "PUT" ? JsonContent.Create(new { }) : null
        };

    [Fact]
    public async Task Bilinenler_disinda_her_adres_giris_ister()
    {
        using var http = app.Api.CreateClient();
        var open = new List<string>();

        foreach (var (method, path) in await ReadEndpointsAsync())
        {
            using var response = await http.SendAsync(CreateRequest(method, path));
            if (response.StatusCode != HttpStatusCode.Unauthorized)
                open.Add($"{method} {path}");
        }

        Assert.Equal(PublicEndpoints, open.Order());
    }

    [Fact]
    public async Task Yonetici_adresleri_normal_kullaniciya_kapalidir()
    {
        var user = await app.NewUserAsync();
        var admin = (await ReadEndpointsAsync()).Where(x => x.Path.StartsWith("/api/admin")).ToList();

        Assert.NotEmpty(admin);

        foreach (var (method, path) in admin)
        {
            using var response = await user.SendAsync(
                method, path.Replace("{id}", "1"), method is "POST" or "PUT" ? new { } : null);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Yetki_degisikligi_acik_oturumda_hemen_gecerlidir()
    {
        var admin = await app.LoginAsAdminAsync();
        var user = await app.NewUserAsync();

        await app.SetRoleAsync(admin, user.Id, UserRole.Admin);
        await user.ExpectAsync(HttpStatusCode.OK, "GET", "/api/admin/stats");

        await app.SetRoleAsync(admin, user.Id, UserRole.User);
        await user.ExpectAsync(HttpStatusCode.Forbidden, "GET", "/api/admin/stats");
    }

    [Fact]
    public async Task Askiya_alinan_hesabin_erisimi_kesilir_verisi_kalir()
    {
        var admin = await app.LoginAsAdminAsync();
        var user = await app.NewUserAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00"));

        await admin.PutAsync<AdminUserResponse>($"/api/admin/users/{user.Id}/status", new { isActive = false });

        var problem = await user.FailAsync(HttpStatusCode.Unauthorized, "GET", "/api/events");
        Assert.Equal("Hesabın askıya alındı.", problem.Title);

        await admin.PutAsync<AdminUserResponse>($"/api/admin/users/{user.Id}/status", new { isActive = true });
        Assert.Single(await user.GetAsync<List<EventResponse>>("/api/events"));
    }

    [Fact]
    public async Task Silinen_kullanicinin_tokeni_gecersizlesir()
    {
        var admin = await app.LoginAsAdminAsync();
        var user = await app.NewUserAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", rule: "FREQ=DAILY;COUNT=3"));

        await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        await user.FailAsync(HttpStatusCode.Unauthorized, "GET", "/api/events");
        await admin.FailAsync(HttpStatusCode.NotFound, "GET", $"/api/admin/users/{user.Id}");
    }

    [Fact]
    public async Task Sistem_yoneticisiz_kalamaz()
    {
        var root = await app.LoginAsAdminAsync();
        await root.FailAsync(HttpStatusCode.Conflict, "PUT",
            $"/api/admin/users/{root.Id}/role", new { role = "User" });

        // İki yönetici aynı anda birbirinin yetkisini almaya çalışır
        var a = await app.NewUserAsync();
        var b = await app.NewUserAsync();
        await app.SetRoleAsync(root, a.Id, UserRole.Admin);
        await app.SetRoleAsync(root, b.Id, UserRole.Admin);

        var responses = await Task.WhenAll(
            a.SendAsync("PUT", $"/api/admin/users/{b.Id}/role", new { role = "User" }),
            b.SendAsync("PUT", $"/api/admin/users/{a.Id}/role", new { role = "User" }));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Forbidden],
            responses.Select(x => x.StatusCode).Order());
    }

    [Fact]
    public async Task Yonetici_etkinlik_iceriginin_yalnizca_sayisini_gorur()
    {
        var admin = await app.LoginAsAdminAsync();
        var user = await app.NewUserAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Çok gizli buluşma"));

        var text = await admin.ExpectAsync(HttpStatusCode.OK, "GET", $"/api/admin/users/{user.Id}");

        Assert.Contains("\"eventCount\":1", text);
        Assert.DoesNotContain("gizli", text);
    }

    [Fact]
    public async Task Hatali_giris_hesabin_var_olup_olmadigini_soylemez()
    {
        var user = await app.NewUserAsync();
        using var http = app.Api.CreateClient();

        async Task<string> LoginAsync(string email)
        {
            using var response = await http.PostAsJsonAsync(
                "/api/account/login", new LoginRequest(email, "Yanlis123"));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            return body.GetProperty("title").GetString()!;
        }

        Assert.Equal(await LoginAsync(user.Email), await LoginAsync("yok@test.local"));
    }
}

/// <summary>Giriş denemelerinin sınırı; sınır küçük olduğu için ayrı uygulamada denenir.</summary>
public class RateLimitTests(RateLimitTests.LimitedApp app) : IClassFixture<RateLimitTests.LimitedApp>
{
    public class LimitedApp : TestApp
    {
        protected override Dictionary<string, string> Settings => new() { ["Auth:AttemptsPerMinute"] = "3" };
    }

    [Fact]
    public async Task Cok_fazla_deneme_engellenir()
    {
        using var http = app.Api.CreateClient();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 4; i++)
        {
            using var response = await http.PostAsJsonAsync(
                "/api/account/login", new LoginRequest("yok@test.local", "Yanlis123"));
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(
            [HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized,
             HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests],
            statuses);
    }
}
