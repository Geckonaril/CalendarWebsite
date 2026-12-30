using System.Globalization;
using System.Threading.RateLimiting;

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
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await Problems.WriteAsync(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    "Çok fazla deneme yaptın. Bir dakika sonra tekrar dene.");
            };
        });
    }
}
