namespace Takvim.Api.Infrastructure;

/// <summary>Bütün yanıtlara eklenen başlıklar ve istek boyutu sınırı.</summary>
public static class ApiSecurity
{
    /// <summary>En uzun açıklamalı etkinlik bile bunun çok altındadır.</summary>
    private const int MaxRequestBytes = 64 * 1024;

    public static void ConfigureLimits(this WebApplicationBuilder builder) =>
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = MaxRequestBytes;
        });

    public static IApplicationBuilder UseApiHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            // Hata yanıtı hazırlanırken başlıklar temizlenir; bu yüzden en son yazılır
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;

                headers.XContentTypeOptions = "nosniff";

                // Yanıtlar kişisel veri içerir; tarayıcıda veya arada saklanmaz
                headers.CacheControl = "no-store";

                return Task.CompletedTask;
            });

            return next();
        });
}
