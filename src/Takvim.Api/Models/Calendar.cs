namespace Takvim.Api.Models;

public class Calendar
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string ColorHex { get; set; } = "#3563E9";

    /// <summary>Kapalıysa etkinlikleri takvim görünümlerinde gizlenir.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Takvim seçilmeden eklenen etkinlikler buraya yazılır.</summary>
    public bool IsDefault { get; set; }

    public int UserId { get; set; }

    public AppUser User { get; set; } = null!;

    public List<CalendarEvent> Events { get; set; } = [];
}
