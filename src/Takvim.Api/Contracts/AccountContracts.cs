using System.ComponentModel.DataAnnotations;

namespace Takvim.Api.Contracts;

public record RegisterRequest(
    [Required(ErrorMessage = "Ad soyad zorunludur."),
     StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    string Name,
    [Required(ErrorMessage = "E-posta adresi zorunludur."),
     EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yaz.")]
    string Email,
    [Required(ErrorMessage = "Parola zorunludur.")]
    string Password
);

/// <param name="RememberMe">true ise oturum 8 saat yerine 30 gün sürer.</param>
public record LoginRequest(
    [Required(ErrorMessage = "E-posta adresi zorunludur."),
     EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yaz.")]
    string Email,
    [Required(ErrorMessage = "Parola zorunludur.")]
    string Password,
    bool RememberMe = false
);

public record LoginResponse(
    int Id,
    string Name,
    string Email,
    string Role,
    string AccessToken,
    DateTime ExpiresAtUtc
);

public record CurrentUserResponse(
    int Id,
    string Name,
    string Email,
    string Role
);

public record ProfileRequest(
    [Required(ErrorMessage = "Ad soyad zorunludur."),
     StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    string Name
);

public record ChangePasswordRequest(
    [Required(ErrorMessage = "Mevcut parola zorunludur.")]
    string CurrentPassword,
    [Required(ErrorMessage = "Yeni parola zorunludur.")]
    string NewPassword
);

public record DeleteAccountRequest(
    [Required(ErrorMessage = "Parola zorunludur.")]
    string Password
);

/// <param name="Code">Yöneticinin verdiği bağlantıdaki tek kullanımlık kod.</param>
public record ResetPasswordRequest(
    [Range(1, int.MaxValue, ErrorMessage = "Kullanıcı zorunludur.")]
    int UserId,
    [Required(ErrorMessage = "Kod zorunludur.")]
    string Code,
    [Required(ErrorMessage = "Yeni parola zorunludur.")]
    string NewPassword
);

public record PasswordResetResponse(
    int UserId,
    string Code,
    DateTime ExpiresAtUtc
);
