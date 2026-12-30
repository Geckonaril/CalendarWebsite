using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>Hesabım sayfası, "Beni hatırla" ve unutulan parola.</summary>
public class AccountTests(TestApp app) : IClassFixture<TestApp>
{
    private const string NewPassword = "YeniParola1";

    // ---------- Kayıt ----------

    [Theory]
    [InlineData("kisa", "Password", "en az 8 karakter")]
    [InlineData("yalnizkucukharf", "Password", "rakam")]
    public async Task Zayif_parola_ilgili_alanin_hatasidir(string password, string field, string message)
    {
        var problem = await RegisterAsync($"{Guid.NewGuid():N}@test.local", password);

        Assert.Contains(message, problem!.Errors[field][0]);
    }

    [Fact]
    public async Task Kayitli_eposta_ile_ikinci_hesap_acilamaz()
    {
        var user = await app.NewUserAsync();

        var problem = await RegisterAsync(user.Email.ToUpperInvariant(), TestApp.Password);

        Assert.Equal(["Email"], problem!.Errors.Keys);
    }

    private async Task<ValidationProblemDetails?> RegisterAsync(string email, string password)
    {
        using var http = app.Api.CreateClient();
        using var response = await http.PostAsJsonAsync(
            "/api/account/register", new RegisterRequest("Deneme", email, password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
    }

    // ---------- Ad ve parola ----------

    [Fact]
    public async Task Ad_degisince_sayfada_yeni_ad_gorunur()
    {
        var (browser, _) = await SignInAsync();

        var saved = await browser.SubmitAsync("/Account/EditName", new() { ["Name"] = "  Işıl Öztürk  " });

        Assert.Equal("/Account", saved.RedirectsTo);
        Assert.Contains("<h1>Işıl Öztürk</h1>", (await browser.OpenAsync("/Account")).Text);
    }

    [Fact]
    public async Task Parola_degisince_yalnizca_diger_oturumlar_kapanir()
    {
        var (browser, user) = await SignInAsync();
        var other = new Browser(app.Web);
        await other.LoginAsync(user.Email);

        var saved = await browser.SubmitAsync("/Account/ChangePassword", new()
        {
            ["CurrentPassword"] = TestApp.Password,
            ["NewPassword"] = NewPassword,
            ["ConfirmPassword"] = NewPassword
        });
        Assert.Equal("/Account", saved.RedirectsTo);

        Assert.Equal(HttpStatusCode.OK, (await browser.OpenAsync("/")).Status);
        Assert.Contains("reason=password", (await other.OpenAsync("/")).RedirectsTo);
        Assert.Equal("Parolan değiştirildiği için oturumun kapatıldı.",
            (await user.FailAsync(HttpStatusCode.Unauthorized, "GET", "/api/events")).Title);

        await app.LoginAsync(user.Email, NewPassword);
    }

    [Fact]
    public async Task Parola_degisikligi_oturumun_suresini_uzatmaz()
    {
        var user = await app.NewUserAsync();

        var session = await user.PutAsync<LoginResponse>("/api/account/password",
            new ChangePasswordRequest(TestApp.Password, NewPassword));

        Assert.Equal(user.Session.ExpiresAtUtc, session.ExpiresAtUtc, TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("YanlisParola1", NewPassword, "CurrentPassword")]
    [InlineData(TestApp.Password, "zayif", "NewPassword")]
    [InlineData(TestApp.Password, TestApp.Password, "NewPassword")]
    public async Task Gecersiz_parola_degisikligi_ilgili_alanda_reddedilir(
        string current, string next, string field)
    {
        var user = await app.NewUserAsync();

        var problem = await user.FailAsync(HttpStatusCode.BadRequest, "PUT",
            "/api/account/password", new ChangePasswordRequest(current, next));

        Assert.Equal([field], problem.Errors.Keys);
        await app.LoginAsync(user.Email); // eski parola geçerli
    }

    [Fact]
    public async Task Acik_oturumdan_parola_denenerek_bulunamaz()
    {
        var user = await app.NewUserAsync();

        for (var i = 0; i < 5; i++)
        {
            await user.FailAsync(HttpStatusCode.BadRequest, "PUT", "/api/account/password",
                new ChangePasswordRequest($"Tahmin{i}xx", NewPassword));
        }

        var problem = await user.FailAsync(HttpStatusCode.BadRequest, "PUT",
            "/api/account/password", new ChangePasswordRequest(TestApp.Password, NewPassword));
        Assert.Contains("10 dakika", problem.Errors["CurrentPassword"][0]);
    }

    // ---------- Beni hatırla ----------

    [Fact]
    public async Task Beni_hatirla_oturumu_30_gun_acik_tutar()
    {
        var user = await app.NewUserAsync();
        var remembered = await app.LoginAsync(user.Email, rememberMe: true);

        Assert.InRange(user.Session.ExpiresAtUtc - DateTime.UtcNow, TimeSpan.FromHours(7.9), TimeSpan.FromHours(8));
        Assert.InRange(remembered.Session.ExpiresAtUtc - DateTime.UtcNow, TimeSpan.FromDays(29.9), TimeSpan.FromDays(30));

        // Tarihsiz çerez tarayıcı kapanınca silinir
        Assert.DoesNotContain("expires=", await ReadCookieAsync(user, rememberMe: false));
        Assert.Contains("expires=", await ReadCookieAsync(user, rememberMe: true));
    }

    private async Task<string> ReadCookieAsync(ApiUserClient user, bool rememberMe)
    {
        var page = await new Browser(app.Web).SubmitAsync("/Account/Login", new()
        {
            ["Email"] = user.Email,
            ["Password"] = TestApp.Password,
            ["RememberMe"] = rememberMe ? "true" : "false"
        });

        return page.Header("Set-Cookie")!.ToLowerInvariant();
    }

    // ---------- Hesap silme ----------

    [Fact]
    public async Task Kullanici_hesabini_parolasiyla_siler()
    {
        var (browser, user) = await SignInAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", rule: "FREQ=DAILY;COUNT=3"));

        var page = await browser.OpenAsync("/Account/Delete");
        Assert.Contains("1 takvimin, içindeki 1 etkinlik", page.Text);

        var wrong = await browser.SubmitAsync("/Account/Delete", new() { ["Password"] = "YanlisParola1" });
        Assert.Contains("Parola hatalı.", wrong.Text);

        var deleted = await browser.SubmitAsync("/Account/Delete", new() { ["Password"] = TestApp.Password });
        Assert.Equal("/Account/Login", deleted.RedirectsTo);
        Assert.Contains("bütün verilerin silindi", (await browser.OpenAsync("/Account/Login")).Text);

        await user.FailAsync(HttpStatusCode.Unauthorized, "GET", "/api/events");
        Assert.Null((await new Browser(app.Web).LoginAsync(user.Email)).RedirectsTo);
    }

    [Fact]
    public async Task Yonetici_hesabini_silemez()
    {
        var admin = await app.LoginAsAdminAsync();

        await admin.FailAsync(HttpStatusCode.Conflict, "POST",
            "/api/account/delete", new DeleteAccountRequest(TestApp.Password));
        await admin.ExpectAsync(HttpStatusCode.OK, "GET", "/api/admin/stats");
    }

    // ---------- Unutulan parola ----------

    [Fact]
    public async Task Sifirlama_baglantisi_bir_kez_calisir()
    {
        var user = await app.NewUserAsync();
        var admin = new Browser(app.Web);
        await admin.LoginAsync(TestApp.AdminEmail);

        var details = $"/Admin/UserDetails/{user.Id}";
        await admin.SubmitAsync(details, $"/Admin/CreatePasswordReset/{user.Id}", []);

        var link = Regex.Match((await admin.OpenAsync(details)).Text, "http://[^\"]+/Account/ResetPassword[^\"]+").Value;
        Assert.DoesNotContain("/Account/ResetPassword", (await admin.OpenAsync(details)).Text);

        // Kullanıcı bağlantıyı kendi tarayıcısında, giriş yapmadan açar
        var path = new Uri(link).PathAndQuery;
        var code = Regex.Match(path, "code=([^&]+)").Groups[1].Value;
        var saved = await ResetAsync(path, user.Id, code);
        Assert.Equal("/Account/Login", saved.RedirectsTo);

        await user.FailAsync(HttpStatusCode.Unauthorized, "GET", "/api/events");
        await app.LoginAsync(user.Email, NewPassword);

        var again = await ResetAsync(path, user.Id, code);
        Assert.Contains("Bağlantı geçersiz veya süresi dolmuş", again.Text);
    }

    private Task<Page> ResetAsync(string page, int userId, string code) =>
        new Browser(app.Web).SubmitAsync(page, "/Account/ResetPassword", new()
        {
            ["UserId"] = userId.ToString(),
            ["Code"] = code,
            ["NewPassword"] = NewPassword,
            ["ConfirmPassword"] = NewPassword
        });

    [Fact]
    public async Task Sifirlama_kodu_baska_hesapta_calismaz()
    {
        var admin = await app.LoginAsAdminAsync();
        var user = await app.NewUserAsync();
        var other = await app.NewUserAsync();
        var reset = await admin.SendAsync("POST", $"/api/admin/users/{user.Id}/password-reset");
        var code = (await reset.Content.ReadFromJsonAsync<PasswordResetResponse>())!.Code;

        using var http = app.Api.CreateClient();

        foreach (var request in new[]
        {
            new ResetPasswordRequest(other.Id, code, NewPassword),
            new ResetPasswordRequest(999_999, code, NewPassword),
            new ResetPasswordRequest(user.Id, "uydurma!", NewPassword)
        })
        {
            using var response = await http.PostAsJsonAsync("/api/account/password-reset", request);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(["Code"], problem!.Errors.Keys);
        }

        await app.LoginAsync(other.Email);
    }

    private async Task<(Browser Browser, ApiUserClient User)> SignInAsync()
    {
        var user = await app.NewUserAsync();
        var browser = new Browser(app.Web);
        await browser.LoginAsync(user.Email);

        return (browser, user);
    }
}
