namespace Takvim.Api.Services;

/// <summary>
/// Aramada Türkçe harfleri ve büyük/küçük harfi eşitler:
/// "Öğrenci İşleri" ile "ogrenci isleri" aynı metin sayılır.
/// </summary>
public static class SearchText
{
    // Aynı sıradaki harfler birbirinin karşılığıdır. "I" ve "İ" de buradadır:
    // küçük harfe çevrilmeleri sunucunun diline göre değişmesin.
    public const string Letters = "ÇçĞğIıİÖöŞşÜüÂâÎîÛû";
    public const string Replacements = "ccggiiioossuuaaiiuu";

    /// <summary>Aranan metni veritabanındakiyle aynı biçime getirir.</summary>
    public static string Fold(string text) =>
        string.Concat(text.Select(c =>
            Letters.IndexOf(c) is var i and >= 0 ? Replacements[i] : c))
            .ToLowerInvariant();

    /// <summary>
    /// PostgreSQL'in translate() işlevi. Yalnızca sorgularda kullanılır;
    /// karşılığı AppDbContext'te tanımlıdır.
    /// </summary>
    public static string Translate(string? text, string letters, string replacements) =>
        throw new NotSupportedException("Yalnızca veritabanı sorgularında kullanılabilir.");
}
