using System.Net;
using System.Net.Http.Json;
using System.Text;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>
/// Bir şeyler ters gittiğinde: veritabanı veya API kapalı, API donmuş, aynı
/// kayıt aynı anda değişiyor. Kullanıcı her durumda anlaşılır bir yanıt almalıdır.
/// </summary>
public class FailureTests(TestApp app) : IClassFixture<TestApp>, IDisposable
{
    public void Dispose()
    {
        app.Database.IsDown = false;
        app.Web.Link.State = LinkState.Up;
    }

    [Fact]
    public async Task Veritabani_kapaliyken_503_doner_acilinca_duzelir()
    {
        var user = await app.NewUserAsync();
        app.Database.IsDown = true;

        var problem = await user.FailAsync(HttpStatusCode.ServiceUnavailable, "GET", "/api/calendars");
        Assert.StartsWith("Veritabanına şu anda ulaşılamıyor", problem.Title);

        app.Database.IsDown = false;
        await user.ExpectAsync(HttpStatusCode.OK, "GET", "/api/calendars");
    }

    [Fact]
    public async Task Ayni_anda_silinen_kayitta_sunucu_hatasi_olusmaz()
    {
        var user = await app.NewUserAsync();

        for (var i = 0; i < 5; i++)
        {
            var ev = await user.AddEventAsync(TestEvents.At("2027-01-04 10:00"));

            var responses = await Task.WhenAll(Enumerable.Range(0, 3)
                .Select(_ => user.SendAsync("DELETE", $"/api/events/{ev.Id}")));

            // Biri siler; diğerleri kaydı bulamaz (404) veya çakışır (409)
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent);
            Assert.All(responses, x => Assert.True((int)x.StatusCode < 500, x.StatusCode.ToString()));
        }
    }

    [Fact]
    public async Task Ayni_hatirlatici_ayni_anda_eklenirse_biri_kalir()
    {
        var user = await app.NewUserAsync();
        var ev = await user.AddEventAsync(TestEvents.At("2027-01-04 10:00"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => user.SendAsync(
            "POST", $"/api/events/{ev.Id}/reminders", new ReminderRequest { MinutesBefore = 10 })));

        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Equal(3, responses.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Bozuk_json_anlasilir_bir_400_doner()
    {
        var user = await app.NewUserAsync();
        using var http = app.Web.CreateClient();

        using var response = await user.SendAsync("POST", "/api/events", "bu bir etkinlik değil");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("System.", text); // .NET tür adları sızmaz
    }

    [Theory]
    [InlineData(LinkState.Refused, HttpStatusCode.ServiceUnavailable, "ulaşılamıyor")]
    [InlineData(LinkState.Hanging, HttpStatusCode.GatewayTimeout, "zamanında yanıt vermedi")]
    public async Task Api_sorununda_takvim_istekleri_aciklamali_hata_doner(
        LinkState state, HttpStatusCode status, string message)
    {
        var browser = await SignInAsync();
        app.Web.Link.State = state;

        var page = await browser.FetchAsync(HttpMethod.Get, "/api/calendars");

        Assert.Equal(status, page.Status);
        Assert.Contains(message, page.Text);
    }

    [Fact]
    public async Task Yaniti_gelmeyen_kaydetmede_kullanici_uyarilir()
    {
        var browser = await SignInAsync();
        var token = await browser.ReadTokenAsync("/");
        app.Web.Link.State = LinkState.Hanging;

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/events")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", token);
        var page = await browser.SendAsync(request);

        Assert.Equal(HttpStatusCode.GatewayTimeout, page.Status);
        Assert.Contains("kaydedilmiş olabilir", page.Text);
    }

    [Fact]
    public async Task Api_kapaliyken_oturum_kaybolmaz()
    {
        var browser = await SignInAsync();

        app.Web.Link.State = LinkState.Refused;
        Assert.Equal(HttpStatusCode.OK, (await browser.OpenAsync("/")).Status);

        app.Web.Link.State = LinkState.Up;
        Assert.Equal(HttpStatusCode.OK, (await browser.FetchAsync(HttpMethod.Get, "/api/calendars")).Status);
    }

    [Fact]
    public async Task Api_kapaliyken_kaydedilen_formdaki_yazilar_kaybolmaz()
    {
        var admin = new Browser(app.Web);
        await admin.LoginAsync(TestApp.AdminEmail);
        var form = new Dictionary<string, string>
        {
            ["Title"] = "Planlı bakım",
            ["Message"] = "Bu gece kısa bir kesinti olacak.",
            ["__RequestVerificationToken"] = await admin.ReadTokenAsync("/Admin/EditAnnouncement")
        };
        app.Web.Link.State = LinkState.Refused;

        var page = await admin.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/Admin/EditAnnouncement")
        {
            Content = new FormUrlEncodedContent(form)
        });

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Contains("Sunucuya şu anda ulaşılamıyor", page.Text);
        Assert.Contains("Bu gece kısa bir kesinti olacak.", page.Text);
    }

    [Fact]
    public async Task Api_kapaliyken_giris_ekrani_nedenini_yazar()
    {
        var user = await app.NewUserAsync();
        app.Web.Link.State = LinkState.Refused;

        var page = await new Browser(app.Web).LoginAsync(user.Email);

        Assert.Contains("Sunucuya şu anda ulaşılamıyor", page.Text);
    }

    private async Task<Browser> SignInAsync()
    {
        var user = await app.NewUserAsync();
        var browser = new Browser(app.Web);
        await browser.LoginAsync(user.Email);

        return browser;
    }
}
