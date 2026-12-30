using System.ComponentModel.DataAnnotations;

namespace Takvim.Web.Models;

// API'nin yanıtları

/// <summary>Giriş yanıtı: kullanıcı ve API token'ı.</summary>
public record ApiSession(
    int Id, string Name, string Email, string Role, string AccessToken, DateTime ExpiresAtUtc);

public record CalendarSummary(int Id, string Name, string ColorHex, int EventCount);

public record CalendarFile(string Name, byte[] Content);

// Formlar

public class RegisterForm
{
    [Required(ErrorMessage = "Adını gir.")]
    [StringLength(100, ErrorMessage = "Ad en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "E-posta adresini gir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi gir.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Bir parola belirle.")]
    [MinLength(8, ErrorMessage = "Parola en az 8 karakter olmalı.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Parolanı tekrar gir.")]
    [Compare(nameof(Password), ErrorMessage = "Parolalar aynı değil.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginForm
{
    [Required(ErrorMessage = "E-posta adresini gir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi gir.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parolanı gir.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public class ProfileForm
{
    [Required(ErrorMessage = "Adını gir.")]
    [StringLength(100, ErrorMessage = "Ad en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = "";
}

/// <summary>Yeni parola belirlenen formların ortak alanları.</summary>
public abstract class NewPasswordForm
{
    [Required(ErrorMessage = "Yeni bir parola belirle.")]
    [MinLength(8, ErrorMessage = "Parola en az 8 karakter olmalı.")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni parolanı tekrar gir.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Parolalar aynı değil.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class ChangePasswordForm : NewPasswordForm
{
    [Required(ErrorMessage = "Mevcut parolanı gir.")]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
}

/// <summary>Kullanıcı ve kod, yöneticinin verdiği bağlantıdan gelir.</summary>
public class ResetPasswordForm : NewPasswordForm
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Bağlantı eksik. Yöneticinden yenisini iste.")]
    public string Code { get; set; } = "";
}

public class DeleteAccountForm
{
    [Required(ErrorMessage = "Parolanı gir.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}
