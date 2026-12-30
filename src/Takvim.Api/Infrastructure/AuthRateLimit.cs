using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Takvim.Api.Infrastructure;

/// <summary>
/// Parola denemesini zorlaştırmak için giriş ve kayıt isteklerini IP adresi
/// başına sınırlar.
/// </summary>
public static class AuthRateLimit
{
    public const string Policy = "auth";

    private const int DefaultAttemptsPerMinute = 10;

    public static IServiceCollection AddAuthRateLimit(
        this IServiceCollection services, IConfiguration configuration)
    {
        var limit = configuration.GetValue(
            "Auth:AttemptsPerMinute", DefaultAttemptsPerMinute);

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Policy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limit,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.OnRejected = async (context, ct) =>
            {
                var response = context.HttpContext.Response;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    response.Headers.RetryAfter =
                        ((int)wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                response.StatusCode = StatusCodes.Status429TooManyRequests;

                await response.WriteAsJsonAsync(
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Çok fazla deneme yaptın. Bir dakika sonra tekrar dene."
                    },
                    options: null,
                    contentType: "application/problem+json",
                    ct);
            };
        });
    }
}
