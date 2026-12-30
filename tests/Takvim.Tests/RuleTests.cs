using Takvim.Api.Services;
using Takvim.Api.Services.Recurrence;

namespace Takvim.Tests;

/// <summary>Veritabanı gerektirmeyen kurallar.</summary>
public class RuleTests
{
    [Theory]
    [InlineData("FREQ=DAILY;INTERVAL=2", "2027-01-01", "01-01 01-03 01-05 01-07")]
    [InlineData("FREQ=WEEKLY;BYDAY=TU,TH", "2027-01-05", "01-05 01-07 01-12 01-14")]
    [InlineData("FREQ=MONTHLY;BYDAY=-1FR", "2027-01-29", "01-29 02-26 03-26 04-30")]
    [InlineData("FREQ=YEARLY", "2024-02-29", "02-29 02-29")] // yalnızca artık yıllarda
    public void Tekrar_gunleri_dogru_hesaplanir(string rule, string start, string expected)
    {
        var first = DateOnly.Parse(start);
        var days = RecurrenceRule.Parse(rule)
            .GetDates(first, first, first.AddYears(5))
            .Take(expected.Split(' ').Length)
            .Select(x => x.ToString("MM-dd"));

        Assert.Equal(expected, string.Join(' ', days));
    }

    [Theory]
    [InlineData("FREQ=DAILY;INTERVAL=0")]
    [InlineData("FREQ=DAILY;COUNT=5;UNTIL=20270101")]
    [InlineData("FREQ=MONTHLY;BYDAY=6MO")]
    [InlineData("her gün")]
    public void Gecersiz_kural_aciklamasiyla_reddedilir(string rule)
    {
        Assert.False(RecurrenceRule.TryParse(rule, out _, out var error));
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("Öğrenci İşleri", "ogrenci isleri")]
    [InlineData("IŞIK", "isik")]
    [InlineData("Kâğıt", "kagit")]
    public void Arama_metni_ortak_bicime_getirilir(string text, string expected) =>
        Assert.Equal(expected, SearchText.Fold(text));

    [Fact]
    public void Resmi_tatiller_dini_bayramlari_da_icerir()
    {
        var holidays = TurkishHolidays.GetBetween(new(2027, 1, 1), new(2028, 1, 1));

        Assert.Contains(holidays, x => x.Date == new DateOnly(2027, 10, 29) && !x.IsHalfDay);
        Assert.Contains(holidays, x => x.Date == new DateOnly(2027, 3, 8) && x.IsHalfDay); // arife
        Assert.Equal(3, holidays.Count(x => x.Name.StartsWith("Ramazan Bayramı ") && !x.IsHalfDay));
    }
}
