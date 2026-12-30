using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Takvim.Api.Contracts;

/// <summary>Aramada hangi etkinliklerin listeleneceği.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EventPeriod>))]
public enum EventPeriod
{
    /// <summary>Süren ve gelecekteki etkinlikler, yakından uzağa.</summary>
    Upcoming,

    /// <summary>Bitmiş etkinlikler, yeniden eskiye.</summary>
    Past
}

/// <summary>Etkinlik arama ölçütleri. Verilen ölçütlerin hepsi birlikte uygulanır.</summary>
public class EventSearchRequest
{
    /// <summary>
    /// Başlık, konum, açıklama ve kategori adında aranır. Kelimelerin hepsi
    /// geçmelidir; Türkçe karakter ve büyük/küçük harf fark etmez.
    /// </summary>
    [StringLength(100, ErrorMessage = "Arama metni en fazla 100 karakter olabilir.")]
    public string? Q { get; set; }

    /// <summary>Yalnızca bu takvimler; birden çok kez yazılabilir.</summary>
    [MaxLength(100, ErrorMessage = "En fazla 100 takvim seçilebilir.")]
    public List<int> CalendarId { get; set; } = [];

    /// <summary>Yalnızca bu kategoriler; birden çok kez yazılabilir.</summary>
    [MaxLength(100, ErrorMessage = "En fazla 100 kategori seçilebilir.")]
    public List<int> CategoryId { get; set; } = [];

    /// <summary>Aralığın başlangıcı (UTC, dahil).</summary>
    public DateTime? From { get; set; }

    /// <summary>Aralığın bitişi (UTC, hariç).</summary>
    public DateTime? To { get; set; }

    /// <summary>Yalnızca açık hatırlatıcısı olanlar.</summary>
    public bool HasReminder { get; set; }

    /// <summary>Yalnızca tekrarlananlar.</summary>
    public bool IsRecurring { get; set; }

    public EventPeriod Period { get; set; } = EventPeriod.Upcoming;

    [Range(1, 10000, ErrorMessage = "Sayfa numarası 1 ile 10000 arasında olmalıdır.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Sayfa boyutu 1 ile 100 arasında olmalıdır.")]
    public int PageSize { get; set; } = 30;
}

/// <param name="Items">
/// Bulunan etkinlikler. Her seri bir kez, en yakın tekrarıyla yer alır.
/// </param>
/// <param name="Page">Sayfa numarası.</param>
/// <param name="PageSize">Sayfadaki en fazla öğe sayısı.</param>
/// <param name="UpcomingCount">Ölçütlere uyan yaklaşan etkinlik sayısı.</param>
/// <param name="PastCount">Ölçütlere uyan geçmiş etkinlik sayısı.</param>
public record EventSearchResponse(
    List<EventResponse> Items,
    int Page,
    int PageSize,
    int UpcomingCount,
    int PastCount
);
