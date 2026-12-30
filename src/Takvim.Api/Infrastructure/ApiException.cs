namespace Takvim.Api.Infrastructure;

/// <summary>
/// İstemciye belirli bir durum kodu ve anlaşılır bir mesajla
/// dönülmesi gereken iş kuralı hatası.
/// </summary>
public class ApiException : Exception
{
    private ApiException(int statusCode, string message, string? field = null)
        : base(message)
    {
        StatusCode = statusCode;
        Field = field;
    }

    public int StatusCode { get; }

    /// <summary>Hata tek bir alana aitse alanın adı.</summary>
    public string? Field { get; }

    public static ApiException Invalid(string field, string message) =>
        new(StatusCodes.Status400BadRequest, message, field);

    public static ApiException Forbidden(string message) =>
        new(StatusCodes.Status403Forbidden, message);

    public static ApiException NotFound(string message) =>
        new(StatusCodes.Status404NotFound, message);

    public static ApiException Conflict(string message) =>
        new(StatusCodes.Status409Conflict, message);
}
