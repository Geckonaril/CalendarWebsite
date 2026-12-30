using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Takvim.Api.Infrastructure;

/// <summary>
/// İşlenmemiş bütün hataların tek çıkış noktası. Her hatayı uygun durum
/// koduna çevirir; teknik ayrıntı yanıta değil, günlüğe yazılır.
/// </summary>
public class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken ct)
    {
        await Problems.WriteAsync(context, Describe(context, exception));
        return true;
    }

    private ProblemDetails Describe(HttpContext context, Exception exception)
    {
        switch (exception)
        {
            // İş kuralı: mesajı kullanıcı için yazılmıştır
            case ApiException error:
                return Describe(error);

            // Yarım veya çok büyük istek gövdesi
            case BadHttpRequestException error:
                return Create(error.StatusCode);

            case var _ when IsConflict(exception):
                _logger.LogWarning(exception, "Eşzamanlı değişiklik çakıştı.");
                return Create(StatusCodes.Status409Conflict,
                    "Bu kayıt aynı anda başka bir yerden değiştirildi. Yenileyip tekrar dene.");

            case var _ when IsDatabaseUnavailable(exception):
                _logger.LogError(exception, "Veritabanına ulaşılamadı.");
                return Create(StatusCodes.Status503ServiceUnavailable);

            default:
                _logger.LogError(exception, "Beklenmeyen hata: {Method} {Path}",
                    context.Request.Method, context.Request.Path);

                // Kullanıcının bildirdiği hata günlükte bu numarayla bulunur
                var problem = Create(StatusCodes.Status500InternalServerError);
                problem.Extensions["traceId"] = context.TraceIdentifier;
                return problem;
        }
    }

    private static ProblemDetails Describe(ApiException error)
    {
        var problem = error.Field is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [error.Field] = [error.Message]
            });

        problem.Status = error.StatusCode;
        problem.Title = error.Message;
        problem.Detail = error.Detail;

        return problem;
    }

    private static ProblemDetails Create(int statusCode, string? title = null) => new()
    {
        Status = statusCode,
        Title = title ?? Problems.TitleOf(statusCode)
    };

    /// <summary>
    /// Kayıt okunduktan sonra başka bir istek onu silmiş veya aynısını eklemiş.
    /// Önceden yapılan denetimlerin arasına giren istekleri veritabanı yakalar.
    /// </summary>
    private static bool IsConflict(Exception exception) =>
        exception is DbUpdateConcurrencyException or DbUpdateException
        {
            InnerException: PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
                    or PostgresErrorCodes.ForeignKeyViolation
            }
        };

    /// <summary>EF Core bağlantı hatasını başka hataların içine sarabilir.</summary>
    private static bool IsDatabaseUnavailable(Exception? exception) => exception switch
    {
        null => false,
        NpgsqlException { IsTransient: true } => true,
        PostgresException { SqlState: PostgresErrorCodes.AdminShutdown } => true,
        _ => IsDatabaseUnavailable(exception.InnerException)
    };
}
