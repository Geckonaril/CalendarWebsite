using Microsoft.AspNetCore.Identity;

namespace Takvim.Api.Models;

public class AppUser : IdentityUser<int>
{
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    /// <summary>
    /// false ise yönetici hesabı askıya almıştır: kullanıcı giriş yapamaz,
    /// açık oturumları da geçersizdir. Verileri silinmez.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginAtUtc { get; set; }

    public List<Calendar> Calendars { get; set; } = [];
}
