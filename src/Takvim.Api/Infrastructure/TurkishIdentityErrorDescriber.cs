using Microsoft.AspNetCore.Identity;

namespace Takvim.Api.Infrastructure;

/// <summary>Kayıt sırasında dönen Identity hatalarının Türkçe karşılıkları.</summary>
public class TurkishIdentityErrorDescriber : IdentityErrorDescriber
{
    private const string EmailInUse = "Bu e-posta adresiyle açılmış bir hesap zaten var.";

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), EmailInUse);

    // Kullanıcı adı olarak e-posta kullanıldığı için aynı mesaj döner
    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), EmailInUse);

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), "E-posta adresi geçerli değil.");

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName),
            "E-posta adresinde yalnızca İngilizce harfler, rakamlar ve - . _ @ + kullanılabilir.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Parola en az {length} karakter olmalıdır.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Parola en az bir rakam içermelidir.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Parola en az bir küçük harf içermelidir.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "Parola en az bir büyük harf içermelidir.");

    private static IdentityError Error(string code, string description) =>
        new() { Code = code, Description = description };
}
