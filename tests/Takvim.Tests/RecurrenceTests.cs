using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>Tekrarlanan etkinlikler ve değişikliğin üç kapsamı.</summary>
public class RecurrenceTests(TestApp app) : IClassFixture<TestApp>
{
    // 4 Ocak 2027 pazartesidir
    private const string Weekly = "FREQ=WEEKLY;BYDAY=MO;COUNT=4";

    private static Task<EventResponse> AddWeeklyAsync(ApiUserClient user) =>
        user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Ders", Weekly));

    private static Task<List<EventResponse>> ListAsync(ApiUserClient user) =>
        user.ListAsync("2027-01-01", "2027-03-01");

    private static string Path(EventResponse ev, RecurrenceScope scope) =>
        $"/api/events/{ev.Id}?scope={scope}&occurrence={ev.OccurrenceStartUtc:yyyy-MM-ddTHH:mm:ssZ}";

    [Fact]
    public async Task Seri_tek_kayittir_listede_acilir()
    {
        var user = await app.NewUserAsync();
        await AddWeeklyAsync(user);

        Assert.Equal(
            ["01-04 10:00 Ders", "01-11 10:00 Ders", "01-18 10:00 Ders", "01-25 10:00 Ders"],
            (await ListAsync(user)).Summarize());
        Assert.Single(await user.GetAsync<List<EventResponse>>("/api/events"));
    }

    [Fact]
    public async Task Yalnizca_bu_etkinlik_digerlerini_degistirmez()
    {
        var user = await app.NewUserAsync();
        await AddWeeklyAsync(user);

        var second = (await ListAsync(user))[1];
        var request = second.ToRequest();
        request.Title = "Telafi";
        request.StartAtUtc = TestEvents.Utc("2027-01-12 14:00");
        request.EndAtUtc = TestEvents.Utc("2027-01-12 15:00");
        await user.PutAsync<EventResponse>(Path(second, RecurrenceScope.This), request);

        Assert.Equal(
            ["01-04 10:00 Ders", "01-12 14:00 Telafi", "01-18 10:00 Ders", "01-25 10:00 Ders"],
            (await ListAsync(user)).Summarize());

        // Değiştirilen tekrar silinince aslı geri gelmemelidir
        var moved = (await ListAsync(user))[1];
        await user.DeleteAsync(Path(moved, RecurrenceScope.This));

        Assert.Equal(
            ["01-04 10:00 Ders", "01-18 10:00 Ders", "01-25 10:00 Ders"],
            (await ListAsync(user)).Summarize());
    }

    [Fact]
    public async Task Bu_ve_sonrakiler_seriyi_boler_toplam_tekrar_sayisi_korunur()
    {
        var user = await app.NewUserAsync();
        await AddWeeklyAsync(user);

        var third = (await ListAsync(user))[2];
        var request = third.ToRequest();
        request.Title = "Lab";
        request.StartAtUtc = TestEvents.Utc("2027-01-18 13:00");
        request.EndAtUtc = TestEvents.Utc("2027-01-18 15:00");
        await user.PutAsync<EventResponse>(Path(third, RecurrenceScope.Following), request);

        Assert.Equal(
            ["01-04 10:00 Ders", "01-11 10:00 Ders", "01-18 13:00 Lab", "01-25 13:00 Lab"],
            (await ListAsync(user)).Summarize());
    }

    [Fact]
    public async Task Tum_etkinlikler_degisince_ozel_degisiklikler_korunur()
    {
        var user = await app.NewUserAsync();
        await AddWeeklyAsync(user);

        var second = (await ListAsync(user))[1];
        var exam = second.ToRequest();
        exam.Title = "Sınav";
        await user.PutAsync<EventResponse>(Path(second, RecurrenceScope.This), exam);

        var last = (await ListAsync(user))[3];
        var request = last.ToRequest();
        request.Title = "Ağ Tabanlı";
        request.StartAtUtc = TestEvents.Utc("2027-01-25 09:00");
        request.EndAtUtc = TestEvents.Utc("2027-01-25 10:00");
        await user.PutAsync<EventResponse>(Path(last, RecurrenceScope.All), request);

        Assert.Equal(
            ["01-04 09:00 Ağ Tabanlı", "01-11 09:00 Sınav", "01-18 09:00 Ağ Tabanlı", "01-25 09:00 Ağ Tabanlı"],
            (await ListAsync(user)).Summarize());
    }

    [Fact]
    public async Task Bu_ve_sonrakiler_silinince_oncekiler_kalir()
    {
        var user = await app.NewUserAsync();
        await AddWeeklyAsync(user);

        await user.DeleteAsync(Path((await ListAsync(user))[2], RecurrenceScope.Following));

        Assert.Equal(["01-04 10:00 Ders", "01-11 10:00 Ders"], (await ListAsync(user)).Summarize());
    }

    [Fact]
    public async Task Yaz_saatine_gecilince_etkinlik_yerel_saatinde_kalir()
    {
        var user = await app.NewUserAsync();
        var start = new DateTime(2027, 3, 12, 14, 0, 0, DateTimeKind.Utc);

        await user.AddEventAsync(new EventRequest
        {
            Title = "New York",
            TimeZoneId = "America/New_York", // 14 Mart 2027'de saatler ileri alınır
            StartAtUtc = start,
            EndAtUtc = start.AddHours(1),
            RecurrenceRule = "FREQ=DAILY;COUNT=4"
        });

        Assert.Equal([14, 14, 13, 13],
            (await user.ListAsync("2027-03-01", "2027-04-01")).Select(x => x.StartAtUtc.Hour));
    }
}
