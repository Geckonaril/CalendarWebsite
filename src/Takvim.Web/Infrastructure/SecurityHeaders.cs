using System.Security.Cryptography;

namespace Takvim.Web.Infrastructure;

/// <summary>
/// Tarayıcıya bu siteye neyin izinli olduğunu söyleyen başlıklar. Sayfaya bir
/// yolla yabancı kod sızsa bile çalıştırılmaz ve veri dışarı gönderilemez.
/// </summary>
public static class SecurityHeaders
{
    private const string NonceKey = "csp-nonce";

    /// <summary>
    /// Satır içi betiğin çalışmasına izin veren, her istekte değişen değer.
    /// </summary>
    public static string GetScriptNonce(this HttpContext context)
    {
        if (context.Items[NonceKey] is not string nonce)
        {
            nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NonceKey] = nonce;
        }

        return nonce;
    }

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                Write(context);
                return Task.CompletedTask;
            });

            return next();
        });

    private static void Write(HttpContext context)
    {
        var headers = context.Response.Headers;

        headers.ContentSecurityPolicy = string.Join("; ",
            "default-src 'self'",
            $"script-src 'self' 'nonce-{context.GetScriptNonce()}'",
            "img-src 'self' data:",
            "object-src 'none'",
            "base-uri 'none'",
            "form-action 'self'",
            "frame-ancestors 'none'"); // site başka bir sayfanın içine gömülemez

        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";

        // Kişisel sayfalar tarayıcıda saklanmaz: çıkıştan sonra geri tuşuyla
        // açılamaz. Stil ve betiklerin kendi önbellek kuralı vardır.
        if (headers.CacheControl.Count == 0)
            headers.CacheControl = "no-store";
    }
}
