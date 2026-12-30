using System.Net;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>Arama, filtreler ve hatırlatmaların kesin zamanları.</summary>
public class SearchAndReminderTests(TestApp app) : IClassFixture<TestApp>
{
    private static readonly DateTime Tomorrow = DateTime.UtcNow.Date.AddDays(1).AddHours(9);

    private static EventRequest Event(string title, DateTime start, Action<EventRequest>? change = null)
    {
        var request = new EventRequest { Title = title, StartAtUtc = start, EndAtUtc = start.AddHours(1) };
        change?.Invoke(request);
        return request;
    }

    private static async Task<List<string>> SearchAsync(ApiUserClient user, string query) =>
        (await user.GetAsync<EventSearchResponse>($"/api/events/search?{query}"))
            .Items.ConvertAll(x => x.Title);

    [Theory]
    [InlineData("ogrenci")]
    [InlineData("ÖĞRENCİ")]
    [InlineData("isik ogrenci")] // kelimelerin sırası önemli değildir
    public async Task Arama_turkce_harf_ve_buyuk_kucuk_harf_ayirmaz(string text)
    {
        var user = await app.NewUserAsync();
        await user.AddEventAsync(Event("Öğrenci işleri", Tomorrow, x => x.Location = "IŞIK Binası"));
        await user.AddEventAsync(Event("Koşu", Tomorrow));

        Assert.Equal(["Öğrenci işleri"], await SearchAsync(user, $"q={Uri.EscapeDataString(text)}"));
    }

    [Fact]
    public async Task Filtreler_birlikte_uygulanir()
    {
        var user = await app.NewUserAsync();
        var category = (await user.GetAsync<List<CategoryResponse>>("/api/categories"))[0];

        await user.AddEventAsync(Event("İkisi de", Tomorrow, x =>
        {
            x.CategoryId = category.Id;
            x.Reminders = [10];
        }));
        await user.AddEventAsync(Event("Yalnızca kategori", Tomorrow, x => x.CategoryId = category.Id));
        await user.AddEventAsync(Event("Yalnızca hatırlatıcı", Tomorrow, x => x.Reminders = [10]));

        Assert.Equal(["İkisi de"], await SearchAsync(user, $"categoryId={category.Id}&hasReminder=true"));
    }

    [Fact]
    public async Task Sonuclar_yaklasan_ve_gecmis_olarak_ayrilir_seri_bir_kez_gelir()
    {
        var user = await app.NewUserAsync();
        await user.AddEventAsync(Event("Eski", Tomorrow.AddDays(-20)));
        await user.AddEventAsync(Event("Yeni", Tomorrow.AddDays(3)));
        await user.AddEventAsync(Event("Seri", Tomorrow.AddDays(-10), x => x.RecurrenceRule = "FREQ=DAILY"));

        Assert.Equal(["Seri", "Yeni"], await SearchAsync(user, "period=Upcoming"));
        Assert.Equal(["Seri", "Eski"], await SearchAsync(user, "period=Past"));
    }

    [Fact]
    public async Task Sayfalar_sirayla_gelir_ayrintilari_eksiksizdir()
    {
        var user = await app.NewUserAsync();
        for (var i = 1; i <= 5; i++)
            await user.AddEventAsync(Event($"Etkinlik {i}", Tomorrow.AddDays(i), x => x.Reminders = [i]));

        var page = await user.GetAsync<EventSearchResponse>("/api/events/search?page=2&pageSize=2");

        Assert.Equal(["Etkinlik 3", "Etkinlik 4"], page.Items.Select(x => x.Title));
        Assert.Equal(5, page.UpcomingCount);

        // Ayrıntılar ikinci bir sorguyla geldiği için ilişkileriyle dolu olmalıdır
        Assert.All(page.Items, x => Assert.Equal("Takvimim", x.CalendarName));
        Assert.Equal([3, 4], page.Items.Select(x => x.Reminders.Single().MinutesBefore));
    }

    [Fact]
    public async Task Hatirlatma_serinin_her_tekrarinda_kendi_zamaninda_calisir()
    {
        var user = await app.NewUserAsync();
        var request = TestEvents.At("2027-02-01 10:00", "Ders", "FREQ=WEEKLY;BYDAY=MO;COUNT=3");
        request.Reminders = [30];
        await user.AddEventAsync(request);

        var reminders = await user.GetAsync<List<ReminderOccurrenceResponse>>(
            "/api/reminders?from=2027-02-01T00:00:00Z&to=2027-02-28T00:00:00Z");

        Assert.Equal(
            [TestEvents.Utc("2027-02-01 09:30"), TestEvents.Utc("2027-02-08 09:30"), TestEvents.Utc("2027-02-15 09:30")],
            reminders.Select(x => x.RemindAtUtc));
    }

    [Fact]
    public async Task Hatirlatici_eklenir_kapatilir_ve_silinir()
    {
        var user = await app.NewUserAsync();
        var ev = await user.AddEventAsync(Event("Toplantı", Tomorrow));

        var reminder = await user.PostAsync<ReminderResponse>(
            $"/api/events/{ev.Id}/reminders", new ReminderRequest { MinutesBefore = 10 });

        // Aynı zamana ikincisi eklenemez
        await user.FailAsync(HttpStatusCode.Conflict, "POST",
            $"/api/events/{ev.Id}/reminders", new ReminderRequest { MinutesBefore = 10 });

        var updated = await user.PutAsync<ReminderResponse>(
            $"/api/reminders/{reminder.Id}", new ReminderRequest { MinutesBefore = 15, IsEnabled = false });
        Assert.False(updated.IsEnabled);

        await user.DeleteAsync($"/api/reminders/{reminder.Id}");
        Assert.Empty((await user.GetAsync<EventResponse>($"/api/events/{ev.Id}")).Reminders);
    }
}
