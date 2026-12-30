using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Takvim.Web.Models;

// API'nin yanıtları

public record AdminStats(
    int Users, int NewUsers, int ActiveUsers, int Admins, int SuspendedUsers,
    int Calendars, int Events, int Reminders);

public record AdminUser(
    int Id, string Name, string Email, string Role, bool IsActive,
    DateTime CreatedAtUtc, DateTime? LastLoginAtUtc, int CalendarCount, int EventCount)
{
    [JsonIgnore]
    public bool IsAdmin => Role == "Admin";

    /// <summary>Adın baş harfleri; resim yerine gösterilir.</summary>
    [JsonIgnore]
    public string Initials => string.Concat(Name
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2)
        .Select(x => char.ToUpper(x[0])));
}

public record PagedList<T>(List<T> Items, int Page, int PageSize, int TotalCount)
{
    [JsonIgnore]
    public int PageCount => Math.Max(1, (TotalCount + PageSize - 1) / PageSize);
}

public record AdminCategory(int Id, string Name, string ColorHex, int EventCount);

public record Announcement(
    int Id, string Title, string Message, DateTime CreatedAtUtc, DateOnly? LastDay, bool IsActive);

// Sayfa modelleri

public record AdminDashboard(
    AdminStats Stats, List<AdminUser> NewestUsers, List<Announcement> Announcements);

/// <summary>Kullanıcı listesinin adres satırındaki ölçütleri.</summary>
public record UserFilter(string? Q, string? Role, string? Status, int Page = 1)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Q) && string.IsNullOrEmpty(Role) && string.IsNullOrEmpty(Status);
}

public record UserListPage(UserFilter Filter, PagedList<AdminUser> Users);

public class CategoryForm
{
    [Required(ErrorMessage = "Kategoriye bir ad ver.")]
    [StringLength(80, ErrorMessage = "Ad en fazla 80 karakter olabilir.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Bir renk seç.")]
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Bir renk seç.")]
    public string ColorHex { get; set; } = "#3563E9";
}

public class AnnouncementForm
{
    [Required(ErrorMessage = "Duyuruya bir başlık ver.")]
    [StringLength(120, ErrorMessage = "Başlık en fazla 120 karakter olabilir.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Duyurunun metnini yaz.")]
    [StringLength(1000, ErrorMessage = "Metin en fazla 1000 karakter olabilir.")]
    public string Message { get; set; } = "";

    [DataType(DataType.Date)]
    public DateOnly? LastDay { get; set; }
}
