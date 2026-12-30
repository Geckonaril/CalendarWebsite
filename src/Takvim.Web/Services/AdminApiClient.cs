using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Takvim.Web.Models;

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
/// Yönetici panelinin API istemcisi. Rolü API denetler; buradaki
/// istekler oturumdaki kullanıcının token'ıyla gider.
/// </summary>
public class AdminApiClient
{
    private readonly HttpClient _http;

    public AdminApiClient(IHttpClientFactory http)
    {
        _http = http.CreateClient("TakvimApi");
    }

    public Task<AdminStats> GetStatsAsync() =>
        GetAsync<AdminStats>("stats");

    // ---------- Kullanıcılar ----------

    public Task<PagedList<AdminUser>> GetUsersAsync(UserFilter filter, int pageSize = 20) =>
        GetAsync<PagedList<AdminUser>>(QueryHelpers.AddQueryString("users",
            new Dictionary<string, string?>
            {
                ["q"] = filter.Q?.Trim(),
                ["role"] = filter.Role,
                ["isActive"] = filter.Status switch
                {
                    "active" => "true",
                    "suspended" => "false",
                    _ => null
                },
                ["page"] = filter.Page.ToString(),
                ["pageSize"] = pageSize.ToString()
            }.Where(x => !string.IsNullOrEmpty(x.Value))));

    public Task<AdminUser> GetUserAsync(int id) =>
        GetAsync<AdminUser>($"users/{id}");

    public Task SetRoleAsync(int id, bool isAdmin) =>
        SendAsync(HttpMethod.Put, $"users/{id}/role", new { role = isAdmin ? "Admin" : "User" });

    public Task SetActiveAsync(int id, bool isActive) =>
        SendAsync(HttpMethod.Put, $"users/{id}/status", new { isActive });

    public Task DeleteUserAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"users/{id}");

    // ---------- Hazır kategoriler ----------

    public Task<List<AdminCategory>> GetCategoriesAsync() =>
        GetAsync<List<AdminCategory>>("categories");

    public Task<AdminCategory> GetCategoryAsync(int id) =>
        GetAsync<AdminCategory>($"categories/{id}");

    /// <summary>id yoksa yeni kategori ekler.</summary>
    public Task SaveCategoryAsync(int? id, CategoryForm form) =>
        SaveAsync("categories", id, form);

    public Task DeleteCategoryAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"categories/{id}");

    // ---------- Duyurular ----------

    public Task<List<Announcement>> GetAnnouncementsAsync() =>
        GetAsync<List<Announcement>>("announcements");

    public Task<Announcement> GetAnnouncementAsync(int id) =>
        GetAsync<Announcement>($"announcements/{id}");

    /// <summary>id yoksa yeni duyuru yayınlar.</summary>
    public Task SaveAnnouncementAsync(int? id, AnnouncementForm form) =>
        SaveAsync("announcements", id, form);

    public Task DeleteAnnouncementAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"announcements/{id}");

    // ---------- İstekler ----------

    private async Task<T> GetAsync<T>(string path)
    {
        using var response = await SendAsync(HttpMethod.Get, path);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private Task SaveAsync(string path, int? id, object body) => id is null
        ? SendAsync(HttpMethod.Post, path, body)
        : SendAsync(HttpMethod.Put, $"{path}/{id}", body);

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/admin/{path}");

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
