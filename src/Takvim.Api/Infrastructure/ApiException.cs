using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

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

/// <summary>ApiException'ları ProblemDetails (RFC 9457) yanıtına çevirir.</summary>
public class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not ApiException error)
            return false;

        var problem = error.Field is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [error.Field] = [error.Message]
            });

        problem.Status = error.StatusCode;
        problem.Title = error.Message;

        context.Response.StatusCode = error.StatusCode;

        await context.Response.WriteAsJsonAsync(
            problem, problem.GetType(), options: null,
            contentType: "application/problem+json", ct);

        return true;
    }
}
