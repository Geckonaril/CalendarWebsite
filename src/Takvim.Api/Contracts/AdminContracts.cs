using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Takvim.Api.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<UserRole>))]
public enum UserRole
{
    User,
    Admin
}

/// <summary>Yönetici panelinin özet sayıları.</summary>
/// <param name="Users">Toplam kullanıcı.</param>
/// <param name="NewUsers">Son yedi günde kaydolanlar.</param>
/// <param name="ActiveUsers">Son yedi günde giriş yapanlar.</param>
/// <param name="Admins">Yöneticiler.</param>
/// <param name="SuspendedUsers">Askıya alınan hesaplar.</param>
/// <param name="Calendars">Toplam takvim.</param>
/// <param name="Events">Toplam etkinlik; her seri bir kez sayılır.</param>
/// <param name="Reminders">Toplam hatırlatıcı.</param>
public record AdminStatsResponse(
    int Users,
    int NewUsers,
    int ActiveUsers,
    int Admins,
    int SuspendedUsers,
    int Calendars,
    int Events,
    int Reminders
);

/// <summary>
/// Yöneticinin gördüğü kullanıcı bilgisi. Kişisel gizlilik için
/// etkinliklerin kendisi değil, yalnızca sayısı yer alır.
/// </summary>
public record AdminUserResponse(
    int Id,
    string Name,
    string Email,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc,
    int CalendarCount,
    int EventCount
);

public class AdminUserQuery
{
    /// <summary>Ad veya e-postada aranır; Türkçe karakter fark etmez.</summary>
    [StringLength(100, ErrorMessage = "Arama metni en fazla 100 karakter olabilir.")]
    public string? Q { get; set; }

    public UserRole? Role { get; set; }

    /// <summary>false: yalnızca askıdakiler, true: yalnızca açık hesaplar.</summary>
    public bool? IsActive { get; set; }

    [Range(1, 10000, ErrorMessage = "Sayfa numarası 1 ile 10000 arasında olmalıdır.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Sayfa boyutu 1 ile 100 arasında olmalıdır.")]
    public int PageSize { get; set; } = 20;
}

public record PagedResponse<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount
);

public class UserRoleRequest
{
    [Required(ErrorMessage = "Rol zorunludur.")]
    public UserRole? Role { get; set; }
}

public class UserStatusRequest
{
    [Required(ErrorMessage = "Hesap durumu zorunludur.")]
    public bool? IsActive { get; set; }
}

public class AnnouncementRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [StringLength(120, ErrorMessage = "Başlık en fazla 120 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Duyuru metni zorunludur.")]
    [StringLength(1000, ErrorMessage = "Duyuru metni en fazla 1000 karakter olabilir.")]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gösterileceği son gün (dahil). Boşsa kaldırılana kadar gösterilir.</summary>
    public DateOnly? LastDay { get; set; }
}

/// <param name="Id">Duyurunun kimliği.</param>
/// <param name="Title">Başlık.</param>
/// <param name="Message">Metin.</param>
/// <param name="CreatedAtUtc">Yayınlandığı zaman.</param>
/// <param name="LastDay">Gösterileceği son gün.</param>
/// <param name="IsActive">Süresi dolmadıysa true.</param>
public record AnnouncementResponse(
    int Id,
    string Title,
    string Message,
    DateTime CreatedAtUtc,
    DateOnly? LastDay,
    bool IsActive
);
