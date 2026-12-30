using System.Net;
using System.Text.Json;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>
/// Tarayıcıdan veritabanına uçtan uca akışlar: oturum, takvim istekleri,
/// yönetici paneli, hata sayfaları ve güvenlik başlıkları.
/// </summary>
public class WebTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public async Task Kayit_giris_ve_etkinlik_ekleme_uctan_uca_calisir()
    {
        var browser = new Browser(app.Web);
        var email = $"{Guid.NewGuid():N}@test.local";

        Assert.StartsWith("/Account/Login", (await browser.OpenAsync("/")).RedirectsTo);

        var registered = await browser.SubmitAsync("/Account/Register", "/Account/Register", new()
        {
            ["Name"] = "Ayşe Çelik",
            ["Email"] = email,
            ["Password"] = TestApp.Password,
            ["ConfirmPassword"] = TestApp.Password
        });
        Assert.Equal("/Account/Login", registered.RedirectsTo);

        Assert.Equal("/", (await browser.LoginAsync(email)).RedirectsTo);
        Assert.Contains("Ayşe Çelik", (await browser.OpenAsync("/")).Text);

        var created = await browser.FetchAsync(
            HttpMethod.Post, "/api/events", TestEvents.At("2027-01-04 10:00", "Uçtan uca"));
        Assert.Equal(HttpStatusCode.Created, created.Status);

        var list = await browser.FetchAsync(HttpMethod.Get,
            "/api/events?from=2027-01-04T00:00:00Z&to=2027-01-05T00:00:00Z");
        Assert.Contains("Uçtan uca", list.Text);
    }

    [Fact]
    public async Task Token_tarayiciya_hic_verilmez()
    {
        var (browser, user) = await SignInAsync();
        var page = await browser.OpenAsync("/");
        var login = await new Browser(app.Web).LoginAsync(user.Email);

        Assert.DoesNotContain("eyJ", page.Text); // JWT'ler böyle başlar
        Assert.Contains("httponly", login.Header("Set-Cookie"), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("//kotu.site")]
    [InlineData("https://kotu.site")]
    public async Task Giristen_sonra_yabanci_siteye_yonlendirilmez(string returnUrl)
    {
        var user = await app.NewUserAsync();

        var page = await new Browser(app.Web).LoginAsync(
            user.Email, query: $"?ReturnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Equal("/", page.RedirectsTo);
    }

    [Fact]
    public async Task Guvenlik_anahtari_olmayan_istek_islenmez()
    {
        var (browser, user) = await SignInAsync();

        var fetch = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/events")
        {
            Content = System.Net.Http.Json.JsonContent.Create(TestEvents.At("2027-01-04 10:00"))
        });
        Assert.Equal(HttpStatusCode.BadRequest, fetch.Status);
        Assert.Contains("süresi doldu", JsonDocument.Parse(fetch.Text).RootElement.GetProperty("title").GetString());

        var form = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/Account/Logout"));
        Assert.Equal(HttpStatusCode.BadRequest, form.Status);
        Assert.Contains("Bu sayfanın süresi doldu", form.Text);

        Assert.Empty(await user.GetAsync<List<EventResponse>>("/api/events"));
    }

    [Fact]
    public async Task Yonetici_adresleri_ve_bilinmeyenler_tarayicidan_gecirilmez()
    {
        var (browser, _) = await SignInAsync();

        foreach (var path in new[] { "/api/admin/users", "/api/account/me", "/api/health/database" })
            Assert.Equal(HttpStatusCode.NotFound, (await browser.OpenAsync(path)).Status);
    }

    [Fact]
    public async Task Olmayan_sayfa_aciklamayla_gosterilir()
    {
        var (browser, _) = await SignInAsync();

        // Giriş yapmayana sayfanın var olup olmadığı söylenmez
        var anonymous = await new Browser(app.Web).OpenAsync("/boyle-bir-sayfa-yok");
        Assert.StartsWith("/Account/Login", anonymous.RedirectsTo);

        var page = await browser.OpenAsync("/boyle-bir-sayfa-yok");

        Assert.Equal(HttpStatusCode.NotFound, page.Status);
        Assert.Contains("Sayfa bulunamadı", page.Text);
    }

    [Fact]
    public async Task Sayfalarda_guvenlik_basliklari_vardir()
    {
        var (browser, _) = await SignInAsync();
        var first = await browser.OpenAsync("/");
        var second = await browser.OpenAsync("/");
        var policy = first.Header("Content-Security-Policy")!;

        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe-inline", policy);
        Assert.NotEqual(policy, second.Header("Content-Security-Policy")); // nonce her istekte yenidir
        Assert.Equal("nosniff", first.Header("X-Content-Type-Options"));
        Assert.Contains("no-store", first.Header("Cache-Control")); // çıkıştan sonra geri tuşu
    }

    [Fact]
    public async Task Etkinlik_listesi_sikistirilarak_gonderilir()
    {
        var (browser, user) = await SignInAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-01 10:00", "Ders", "FREQ=DAILY;COUNT=60"));

        async Task<(string? Encoding, long Size)> LoadAsync(string? encoding)
        {
            var request = new HttpRequestMessage(HttpMethod.Get,
                "/api/events?from=2027-01-01T00:00:00Z&to=2027-03-01T00:00:00Z");
            if (encoding is not null)
                request.Headers.Add("Accept-Encoding", encoding);

            var page = await browser.SendAsync(request);
            return (page.Header("Content-Encoding"), (await page.Response.Content.ReadAsByteArrayAsync()).Length);
        }

        var plain = await LoadAsync(null);
        var compressed = await LoadAsync("br");

        Assert.Equal("br", compressed.Encoding);
        Assert.True(compressed.Size * 10 < plain.Size, $"{plain.Size} → {compressed.Size}");
    }

    [Fact]
    public async Task Yonetici_paneli_role_gore_aninda_acilir_ve_kapanir()
    {
        var admin = await app.LoginAsAdminAsync();
        var (browser, user) = await SignInAsync();

        Assert.Contains("AccessDenied", (await browser.OpenAsync("/Admin")).RedirectsTo);

        await app.SetRoleAsync(admin, user.Id, UserRole.Admin);
        Assert.Equal(HttpStatusCode.OK, (await browser.OpenAsync("/Admin")).Status);

        await app.SetRoleAsync(admin, user.Id, UserRole.User);
        Assert.Contains("AccessDenied", (await browser.OpenAsync("/Admin")).RedirectsTo);
    }

    [Fact]
    public async Task Askiya_alinan_kullanici_nedeniyle_giris_ekranina_gonderilir()
    {
        var admin = await app.LoginAsAdminAsync();
        var (browser, user) = await SignInAsync();

        await admin.PutAsync<AdminUserResponse>($"/api/admin/users/{user.Id}/status", new { isActive = false });

        var page = await browser.OpenAsync("/");
        Assert.Contains("reason=suspended", page.RedirectsTo);
        Assert.Contains("askıya alındığı için", (await browser.OpenAsync(page.RedirectsTo!)).Text);
    }

    [Fact]
    public async Task Kullanicinin_yazdigi_html_calistirilmaz()
    {
        var admin = new Browser(app.Web);
        await admin.LoginAsync(TestApp.AdminEmail);
        await app.NewUserAsync("<img src=x onerror=alert(1)>");

        // Sayfanın ham hâli: etiket olarak değil, metin olarak yazılmış olmalıdır
        var page = await admin.OpenAsync("/Admin/Users");
        var raw = await page.Response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("<img src=x", raw);
        Assert.Contains("&lt;img src=x", raw);
    }

    private async Task<(Browser Browser, ApiUserClient User)> SignInAsync()
    {
        var user = await app.NewUserAsync();
        var browser = new Browser(app.Web);
        await browser.LoginAsync(user.Email);

        return (browser, user);
    }
}
