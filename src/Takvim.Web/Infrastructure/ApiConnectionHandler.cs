using System.Net;

namespace Takvim.Web.Infrastructure;

/// <summary>
/// API'nin yanıtını en fazla belirli bir süre bekler. Süre dolunca oluşan
/// iptal hatasını bağlantı hatasına çevirir; böylece çağıran kod "ulaşılamıyor"
/// ve "yanıt vermiyor" durumlarını tek yerde karşılar.
/// </summary>
public class ApiConnectionHandler : DelegatingHandler
{
    private readonly TimeSpan _limit;

    public ApiConnectionHandler(IConfiguration configuration)
    {
        _limit = TimeSpan.FromSeconds(
            configuration.GetValue("ApiTimeoutSeconds", 15));
    }

    /// <summary>
    /// Kullanıcıya gösterilecek açıklama. Yanıtı gelmeyen değişiklik yapılmış
    /// olabilir; kullanıcı aynı kaydı ikinci kez eklemesin diye söylenir.
    /// </summary>
    public static string Describe(HttpRequestException ex, bool isChange) =>
        ex.StatusCode != HttpStatusCode.GatewayTimeout
            ? "Sunucuya şu anda ulaşılamıyor. Biraz sonra tekrar dene."
            : isChange
                ? "Sunucu zamanında yanıt vermedi. Değişiklik kaydedilmiş olabilir, kontrol et."
                : "Sunucu zamanında yanıt vermedi. Biraz sonra tekrar dene.";

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_limit);

        try
        {
            return await base.SendAsync(request, timeout.Token);
        }
        catch (OperationCanceledException ex)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException(
                $"Takvim+ API'si {_limit.TotalSeconds} saniyede yanıt vermedi.",
                ex, HttpStatusCode.GatewayTimeout);
        }
    }
}
