using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Takvim.Api.Contracts;
using Takvim.Tests.Infrastructure;

namespace Takvim.Tests;

/// <summary>Takvimlerin iCalendar (RFC 5545) dosyası olarak indirilmesi.</summary>
public class ExportTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact]
    public async Task Etkinligin_butun_bilgileri_dosyaya_yazilir()
    {
        var user = await app.NewUserAsync();
        var request = TestEvents.At("2027-01-04 10:00", "Sınav; ağ, güvenlik");
        request.Description = "İlk satır\nİkinci satır \\ son";
        request.Location = "D-204";
        request.Reminders = [10, 1440];
        await user.AddEventAsync(request);

        var file = await ExportAsync(user);

        Assert.Contains("SUMMARY:Sınav\\; ağ\\, güvenlik", file);
        Assert.Contains("DESCRIPTION:İlk satır\\nİkinci satır \\\\ son", file);
        Assert.Contains("LOCATION:D-204", file);
        Assert.Contains("DTSTART:20270104T070000Z", file);
        Assert.Contains("DTEND:20270104T080000Z", file);
        Assert.Contains("TRIGGER:-PT10M", file);
        Assert.Contains("TRIGGER:-PT1440M", file);
    }

    [Fact]
    public async Task Tum_gun_etkinligi_gun_olarak_yazilir()
    {
        var user = await app.NewUserAsync();
        var request = TestEvents.At("2027-01-04 00:00", "Gezi");
        request.EndAtUtc = TestEvents.Utc("2027-01-06 00:00");
        request.IsAllDay = true;
        request.Reminders = [-540]; // aynı gün 09.00
        await user.AddEventAsync(request);

        var file = await ExportAsync(user);

        Assert.Contains("DTSTART;VALUE=DATE:20270104", file);
        Assert.Contains("DTEND;VALUE=DATE:20270106", file);
        Assert.Contains("TRIGGER:PT540M", file);
    }

    [Fact]
    public async Task Seri_kurali_ve_istisnalariyla_yazilir()
    {
        var user = await app.NewUserAsync();
        var series = await user.AddEventAsync(
            TestEvents.At("2027-01-04 10:00", "Ders", "FREQ=DAILY;UNTIL=20270110"));

        // İkinci gün silinir, üçüncü gün iki saat ileri alınır
        await user.DeleteAsync($"/api/events/{series.Id}?scope=This&occurrence=2027-01-05T07:00:00Z");
        await user.PutAsync<EventResponse>(
            $"/api/events/{series.Id}?scope=This&occurrence=2027-01-06T07:00:00Z",
            TestEvents.At("2027-01-06 12:00", "Telafi"));

        var file = await ExportAsync(user);

        Assert.Contains("DTSTART;TZID=Europe/Istanbul:20270104T100000", file);
        // Bitiş günü dahildir: 10 Ocak'ın Türkiye saatiyle son anı
        Assert.Contains("RRULE:FREQ=DAILY;UNTIL=20270110T205959Z", file);
        Assert.Contains("EXDATE;TZID=Europe/Istanbul:20270105T100000", file);
        Assert.Contains("RECURRENCE-ID;TZID=Europe/Istanbul:20270106T100000", file);
        Assert.Contains("DTSTART;TZID=Europe/Istanbul:20270106T120000", file);
        Assert.Single(Regex.Matches(file, "UID:.*").Select(x => x.Value.Trim()).Distinct());
    }

    [Fact]
    public async Task Yaz_saati_uygulayan_dilimin_gecisleri_yazilir()
    {
        var user = await app.NewUserAsync();
        var request = TestEvents.At("2027-03-01 11:00", "Berlin toplantısı", "FREQ=WEEKLY;BYDAY=MO;COUNT=8");
        request.TimeZoneId = "Europe/Berlin";
        await user.AddEventAsync(request);

        var file = await ExportAsync(user);

        // 28 Mart 2027, 02.00'de saat bir ileri alınır
        Assert.Matches("BEGIN:DAYLIGHT\r\nDTSTART:20270328T020000\r\nTZOFFSETFROM:\\+0100\r\nTZOFFSETTO:\\+0200", file);
        Assert.Contains("DTSTART;TZID=Europe/Berlin:20270301T090000", file);
    }

    [Fact]
    public async Task Tek_takvim_indirilince_digerleri_ve_baskasininki_karismaz()
    {
        var user = await app.NewUserAsync();
        var school = await user.PostAsync<CalendarResponse>("/api/calendars",
            new CalendarRequest { Name = "Dönem Projesi", ColorHex = "#2A8FA8" });
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Kişisel"));
        var request = TestEvents.At("2027-01-05 10:00", "Teslim");
        request.CalendarId = school.Id;
        await user.AddEventAsync(request);

        using var response = await user.SendAsync("GET", $"/api/calendars/export?calendarId={school.Id}");
        var file = await response.Content.ReadAsStringAsync();

        Assert.Equal("donem-projesi.ics", response.Content.Headers.ContentDisposition?.FileName);
        Assert.Contains("X-WR-CALNAME:Dönem Projesi", file);
        Assert.Contains("SUMMARY:Teslim", file);
        Assert.DoesNotContain("Kişisel", file);

        var stranger = await app.NewUserAsync();
        await stranger.FailAsync(HttpStatusCode.NotFound, "GET", $"/api/calendars/export?calendarId={school.Id}");
        Assert.DoesNotContain("BEGIN:VEVENT", await ExportAsync(stranger));
    }

    [Fact]
    public async Task Baska_takvime_tasinan_tekrar_iki_dosyada_da_dogrudur()
    {
        var user = await app.NewUserAsync();
        var other = await user.PostAsync<CalendarResponse>("/api/calendars",
            new CalendarRequest { Name = "Diğer", ColorHex = "#2A8FA8" });
        var series = await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Ders", "FREQ=DAILY;COUNT=3"));
        var moved = TestEvents.At("2027-01-05 10:00", "Taşınan");
        moved.CalendarId = other.Id;
        await user.PutAsync<EventResponse>(
            $"/api/events/{series.Id}?scope=This&occurrence=2027-01-05T07:00:00Z", moved);

        var source = await ExportAsync(user, series.CalendarId);
        var target = await ExportAsync(user, other.Id);

        Assert.Contains("EXDATE;TZID=Europe/Istanbul:20270105T100000", source);
        Assert.DoesNotContain("Taşınan", source);
        Assert.Contains("SUMMARY:Taşınan", target);
        Assert.DoesNotContain("RECURRENCE-ID", target);
        Assert.DoesNotContain("RRULE", target);
    }

    [Fact]
    public async Task Uzun_satirlar_harfleri_bolmeden_75_baytta_kirilir()
    {
        var user = await app.NewUserAsync();
        var title = string.Concat(Enumerable.Repeat("Çığ öşü 🎓 ", 12)).Trim();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", title));

        using var response = await user.SendAsync("GET", "/api/calendars/export");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var file = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);

        Assert.All(file.Split("\r\n"), line => Assert.InRange(Encoding.UTF8.GetByteCount(line), 0, 75));
        Assert.Contains($"SUMMARY:{title}", file.Replace("\r\n ", ""));
    }

    [Fact]
    public async Task Hesabim_sayfasindan_dosya_iner()
    {
        var user = await app.NewUserAsync();
        await user.AddEventAsync(TestEvents.At("2027-01-04 10:00", "Tarayıcıdan"));
        var browser = new Browser(app.Web);
        await browser.LoginAsync(user.Email);

        Assert.Contains("/Account/Export", (await browser.OpenAsync("/Account")).Text);
        var file = await browser.OpenAsync("/Account/Export");

        Assert.Equal("text/calendar", file.Response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("attachment", file.Header("Content-Disposition"));
        Assert.Contains("SUMMARY:Tarayıcıdan", file.Text);

        // Olmayan takvim indirilemez, kullanıcı sayfada bilgilendirilir
        Assert.Equal("/Account", (await browser.OpenAsync("/Account/Export?calendarId=999999")).RedirectsTo);
        Assert.Contains("Takvim bulunamadı.", (await browser.OpenAsync("/Account")).Text);
    }

    private static async Task<string> ExportAsync(ApiUserClient user, int? calendarId = null)
    {
        var file = await user.ExpectAsync(
            HttpStatusCode.OK, "GET", $"/api/calendars/export?calendarId={calendarId}");

        // Bölünen satırlar okunurken birleştirilir
        return file.Replace("\r\n ", "");
    }
}
