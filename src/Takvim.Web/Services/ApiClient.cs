using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Takvim.Web.Services;

/// <summary>API'nin başarısız yanıtı (ProblemDetails).</summary>
public class ApiRequestException : Exception
{
    public ApiRequestException(HttpStatusCode statusCode, ApiProblem? problem)
        : base(problem?.Title ?? "İşlem tamamlanamadı. Biraz sonra tekrar dene.")
    {
        StatusCode = statusCode;
        Reason = problem?.Reason;
        Errors = problem?.Errors ?? [];
    }

    public HttpStatusCode StatusCode { get; }

    /// <summary>401 yanıtında oturumun neden geçersiz olduğu.</summary>
    public string? Reason { get; }

    /// <summary>Alan adına göre doğrulama hataları.</summary>
    public Dictionary<string, string[]> Errors { get; }
}

public record ApiProblem(string? Title, string? Reason, Dictionary<string, string[]>? Errors)
{
    /// <summary>Yanıtın gövdesini okur; ProblemDetails değilse null döner.</summary>
    public static async Task<ApiProblem?> ReadAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiProblem>();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// Sunucuda hazırlanan sayfaların API istemcilerinin ortak tabanı. İstekler
/// oturumdaki kullanıcının token'ıyla gider; başarısız yanıt istisnaya çevrilir.
/// </summary>
public abstract class ApiClient
{
    private readonly HttpClient _http;
    private readonly string _root;

    protected ApiClient(IHttpClientFactory http, string root)
    {
        _http = http.CreateClient("TakvimApi");
        _root = root;
    }

    protected async Task<T> GetAsync<T>(string path) =>
        await SendAsync<T>(HttpMethod.Get, path);

    protected async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        using var response = await RequestAsync(method, path, body);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    protected async Task SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await RequestAsync(method, path, body);
    }

    protected async Task<HttpResponseMessage> RequestAsync(
        HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, _root + path);

        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType());

        var response = await _http.SendAsync(request);

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            throw new ApiRequestException(
                response.StatusCode, await ApiProblem.ReadAsync(response));
        }
    }
}
