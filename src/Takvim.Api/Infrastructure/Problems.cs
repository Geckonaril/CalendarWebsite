using Microsoft.AspNetCore.Mvc;

namespace Takvim.Api.Infrastructure;

/// <summary>Controller'dan dönen ProblemDetails yanıtı.</summary>
public class ProblemResult(ProblemDetails problem) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context) =>
        Problems.WriteAsync(context.HttpContext, problem);
}

/// <summary>
/// Bütün hata yanıtları aynı biçimdedir: ProblemDetails (RFC 9457) ve
/// kullanıcıya olduğu gibi gösterilebilecek Türkçe bir başlık.
/// </summary>
public static class Problems
{
    public static Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        context.Response.StatusCode = problem.Status!.Value;

        return context.Response.WriteAsJsonAsync(
            problem, problem.GetType(), options: null,
            contentType: "application/problem+json",
            context.RequestAborted);
    }

    public static Task WriteAsync(HttpContext context, int statusCode, string? title = null) =>
        WriteAsync(context, new ProblemDetails
        {
            Status = statusCode,
            Title = title ?? TitleOf(statusCode)
        });

    /// <summary>Framework'ün kendi ürettiği hata kodlarının açıklaması.</summary>
    public static string TitleOf(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Gönderilen bilgilerde hata var.",
        StatusCodes.Status404NotFound => "Aradığın kayıt veya adres bulunamadı.",
        StatusCodes.Status405MethodNotAllowed => "Bu adres bu işlemi desteklemiyor.",
        StatusCodes.Status413PayloadTooLarge => "Gönderilen veri çok büyük.",
        StatusCodes.Status415UnsupportedMediaType => "Veri JSON olarak gönderilmelidir.",
        StatusCodes.Status503ServiceUnavailable =>
            "Veritabanına şu anda ulaşılamıyor. Biraz sonra tekrar dene.",
        _ => "Beklenmeyen bir sorun oluştu. Biraz sonra tekrar dene."
    };
}
