using System.Net;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>Etkinlik CRUD, veri doğrulama ve kullanıcıların birbirinden ayrılması.</summary>
public class EventTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public async Task Etkinlik_eklenir_okunur_guncellenir_ve_silinir()
    {
        var user = await app.NewUserAsync();

        var created = await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Toplantı"));
        Assert.Equal("Takvimim", created.CalendarName); // varsayılan takvime eklenir

        var request = created.ToRequest();
        request.Title = "Proje toplantısı";
        request.Location = "Lab 2";
        await user.PutAsync<EventResponse>($"/api/events/{created.Id}", request);

        var read = await user.GetAsync<EventResponse>($"/api/events/{created.Id}");
        Assert.Equal("Proje toplantısı", read.Title);
        Assert.Equal("Lab 2", read.Location);

        await user.DeleteAsync($"/api/events/{created.Id}");
        await user.FailAsync(HttpStatusCode.NotFound, "GET", $"/api/events/{created.Id}");
    }

    [Fact]
    public async Task Aralikla_listelemede_bitis_haric_tutulur()
    {
        var user = await app.NewUserAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 02:00", "Gece")); // 3 Ocak 23.00 UTC'de biter
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Gündüz"));

        Assert.Equal(["01-04 10:00 Gündüz"], (await user.ListAsync("2027-01-04", "2027-01-05")).Summarize());
    }

    public static TheoryData<string, EventRequest> InvalidRequests => new()
    {
        { "Title", TestEvents.At("2027-01-04 10:00", "   ") },
        { "Title", TestEvents.At("2027-01-04 10:00", new string('a', 201)) },
        { "EndAtUtc", With(x => x.EndAtUtc = x.StartAtUtc!.Value.AddMinutes(-1)) },
        { "EndAtUtc", With(x => x.EndAtUtc = x.StartAtUtc!.Value.AddDays(400)) },
        { "ColorHex", With(x => x.ColorHex = "mavi") },
        { "TimeZoneId", With(x => x.TimeZoneId = "Mars/Olympus") },
        { "Reminders", With(x => x.Reminders = [5, 5]) },
        { "Reminders", With(x => x.Reminders = [1, 2, 3, 4, 5, 6]) },
        { "RecurrenceRule", With(x => x.RecurrenceRule = "FREQ=WEEKLY") },
        { "RecurrenceRule", With(x => x.RecurrenceRule = "FREQ=DAILY;COUNT=0") }
    };

    private static EventRequest With(Action<EventRequest> change)
    {
        var request = TestEvents.At("2027-01-04 10:00");
        change(request);
        return request;
    }

    [Theory]
    [MemberData(nameof(InvalidRequests), DisableDiscoveryEnumeration = true)]
    public async Task Gecersiz_etkinlik_alan_adiyla_reddedilir(string field, EventRequest request)
    {
        var user = await app.NewUserAsync();

        var problem = await user.FailAsync(HttpStatusCode.BadRequest, "POST", "/api/events", request);

        Assert.Contains(field, problem.Errors.Keys);
        Assert.Empty(await user.GetAsync<List<EventResponse>>("/api/events"));
    }

    [Fact]
    public async Task Baska_kullanicinin_kayitlari_yokmus_gibi_davranir()
    {
        var owner = await app.NewUserAsync();
        var other = await app.NewUserAsync();

        var request = TestEvents.At("2027-01-04 10:00", "Gizli");
        request.Reminders = [10];
        var ev = await owner.AddEventAsync(request);
        var reminderId = ev.Reminders[0].Id;

        string[] paths =
        [
            $"/api/events/{ev.Id}", $"/api/calendars/{ev.CalendarId}", $"/api/reminders/{reminderId}"
        ];

        foreach (var path in paths)
        {
            await other.FailAsync(HttpStatusCode.NotFound, "GET", path);
            await other.FailAsync(HttpStatusCode.NotFound, "DELETE", path);
        }

        await other.FailAsync(HttpStatusCode.NotFound, "PUT", $"/api/events/{ev.Id}", ev.ToRequest());
        Assert.Empty(await other.ListAsync("2027-01-01", "2027-02-01"));

        // Kendi etkinliğini başkasının takvimine de yazamaz
        var stolen = TestEvents.At("2027-01-05 10:00");
        stolen.CalendarId = ev.CalendarId;
        await other.FailAsync(HttpStatusCode.BadRequest, "POST", "/api/events", stolen);

        Assert.Equal("Gizli", (await owner.GetAsync<EventResponse>($"/api/events/{ev.Id}")).Title);
    }

    [Fact]
    public async Task Takvim_silinirken_etkinlikleri_baska_takvime_tasinabilir()
    {
        var user = await app.NewUserAsync();
        var school = await user.PostAsync<CalendarResponse>(
            "/api/calendars", new CalendarRequest { Name = "Okul", ColorHex = "#1F8540" });
        var target = (await user.GetAsync<List<CalendarResponse>>("/api/calendars")).Single(x => x.IsDefault);

        var request = TestEvents.At("2027-01-04 10:00");
        request.CalendarId = school.Id;
        var ev = await user.AddEventAsync(request);

        await user.DeleteAsync($"/api/calendars/{school.Id}?moveTo={target.Id}");

        Assert.Equal(target.Id, (await user.GetAsync<EventResponse>($"/api/events/{ev.Id}")).CalendarId);
    }
}
