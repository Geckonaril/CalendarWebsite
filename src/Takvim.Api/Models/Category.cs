namespace Takvim.Api.Models;

public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#4CAF50";

    /// <summary>
    /// Kategorinin sahibi. Boşsa tüm kullanıcıların gördüğü
    /// hazır kategoridir ve kullanıcılar tarafından değiştirilemez.
    /// </summary>
    public int? UserId { get; set; }

    public AppUser? User { get; set; }

    public List<CalendarEvent> Events { get; set; } = [];
}
