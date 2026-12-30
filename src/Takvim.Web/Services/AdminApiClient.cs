using Microsoft.AspNetCore.WebUtilities;
using Takvim.Web.Models;

namespace Takvim.Web.Services;

/// <summary>
/// Yönetici panelinin API istemcisi. Rolü API denetler; buradaki
/// istekler oturumdaki kullanıcının token'ıyla gider.
/// </summary>
public class AdminApiClient : ApiClient
{
    public AdminApiClient(IHttpClientFactory http)
        : base(http, "/api/admin/")
    {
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

    /// <summary>Parolasını unutan kullanıcı için tek kullanımlık kod.</summary>
    public Task<PasswordReset> CreatePasswordResetAsync(int id) =>
        SendAsync<PasswordReset>(HttpMethod.Post, $"users/{id}/password-reset");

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

    private Task SaveAsync(string path, int? id, object body) => id is null
        ? SendAsync(HttpMethod.Post, path, body)
        : SendAsync(HttpMethod.Put, $"{path}/{id}", body);
}
