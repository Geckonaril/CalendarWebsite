namespace Takvim.Api.Models;

/// <summary>Yöneticinin bütün kullanıcılara gösterdiği duyuru.</summary>
public class Announcement
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Gösterileceği son gün (dahil); boşsa kaldırılana kadar kalır.</summary>
    public DateOnly? LastDay { get; set; }
}
