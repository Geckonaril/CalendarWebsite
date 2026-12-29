using System.ComponentModel.DataAnnotations;

namespace Takvim.Api.Contracts;

internal static class ColorFormat
{
    public const string Pattern = "^#[0-9a-fA-F]{6}$";
    public const string Error = "Renk #RRGGBB biçiminde olmalıdır.";
}

public class CalendarRequest
{
    [Required(ErrorMessage = "Takvim adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Takvim adı en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Renk zorunludur.")]
    [RegularExpression(ColorFormat.Pattern, ErrorMessage = ColorFormat.Error)]
    public string ColorHex { get; set; } = string.Empty;

    /// <summary>Etkinlikleri takvim görünümlerinde gösterilsin mi?</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// true gönderilirse bu takvim varsayılan olur ve eskisinin işareti kalkar.
    /// </summary>
    public bool IsDefault { get; set; }
}

public record CalendarResponse(
    int Id,
    string Name,
    string? Description,
    string ColorHex,
    bool IsVisible,
    bool IsDefault,
    int EventCount
);

public class CategoryRequest
{
    [Required(ErrorMessage = "Kategori adı zorunludur.")]
    [StringLength(80, ErrorMessage = "Kategori adı en fazla 80 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Renk zorunludur.")]
    [RegularExpression(ColorFormat.Pattern, ErrorMessage = ColorFormat.Error)]
    public string ColorHex { get; set; } = string.Empty;
}

/// <param name="IsSystem">
/// true ise herkese açık hazır kategoridir; kullanıcı değiştiremez.
/// </param>
/// <param name="EventCount">Kullanıcının bu kategorideki etkinlik sayısı.</param>
public record CategoryResponse(
    int Id,
    string Name,
    string ColorHex,
    bool IsSystem,
    int EventCount
);

/// <param name="IsHalfDay">Tatil saat 13.00'te başlıyorsa (arife ve 28 Ekim) true.</param>
public record HolidayResponse(
    DateOnly Date,
    string Name,
    bool IsHalfDay
);
