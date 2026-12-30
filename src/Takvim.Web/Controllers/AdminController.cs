using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Takvim.Web.Models;
using Takvim.Web.Services;

namespace Takvim.Web.Controllers;

/// <summary>
/// Yönetici paneli. Sayfalar sunucuda hazırlanır; veriler API'nin yalnızca
/// yöneticilere açık adreslerinden gelir.
/// </summary>
[Authorize(Roles = "Admin")]
public class AdminController : ApiPageController
{
    private readonly AdminApiClient _api;

    public AdminController(AdminApiClient api)
    {
        _api = api;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var stats = _api.GetStatsAsync();
        var users = _api.GetUsersAsync(new UserFilter(null, null, null), pageSize: 5);
        var announcements = _api.GetAnnouncementsAsync();

        return View(new AdminDashboard(
            await stats,
            (await users).Items,
            (await announcements).Where(x => x.IsActive).ToList()));
    }

    // ---------- Kullanıcılar ----------

    [HttpGet]
    public async Task<IActionResult> Users(UserFilter filter) =>
        View(new UserListPage(filter, await _api.GetUsersAsync(filter)));

    [HttpGet]
    public async Task<IActionResult> UserDetails(int id) =>
        View(await _api.GetUserAsync(id));

    [HttpPost]
    public Task<IActionResult> SetRole(int id, bool isAdmin) => RunAsync(
        () => _api.SetRoleAsync(id, isAdmin),
        isAdmin ? "Kullanıcı artık yönetici." : "Yönetici yetkisi alındı.",
        RedirectToAction(nameof(UserDetails), new { id }));

    [HttpPost]
    public Task<IActionResult> SetStatus(int id, bool isActive) => RunAsync(
        () => _api.SetActiveAsync(id, isActive),
        isActive ? "Hesap yeniden açıldı." : "Hesap askıya alındı, açık oturumları kapandı.",
        RedirectToAction(nameof(UserDetails), new { id }));

    /// <summary>
    /// Parola sıfırlama bağlantısı oluşturur. Bağlantı saklanmaz, yönlendirilen
    /// sayfada yalnızca bir kez gösterilir.
    /// </summary>
    [HttpPost]
    public Task<IActionResult> CreatePasswordReset(int id) => RunAsync(
        async () =>
        {
            var reset = await _api.CreatePasswordResetAsync(id);

            TempData["ResetLink"] = Url.Action(
                "ResetPassword", "Account",
                new { user = reset.UserId, code = reset.Code }, Request.Scheme);
        },
        "Parola sıfırlama bağlantısı hazır.",
        RedirectToAction(nameof(UserDetails), new { id }));

    [HttpPost]
    public Task<IActionResult> DeleteUser(int id) => RunAsync(
        () => _api.DeleteUserAsync(id),
        "Kullanıcı ve bütün verileri silindi.",
        RedirectToAction(nameof(Users)));

    // ---------- Hazır kategoriler ----------

    [HttpGet]
    public async Task<IActionResult> Categories() =>
        View(await _api.GetCategoriesAsync());

    [HttpGet]
    public async Task<IActionResult> EditCategory(int? id)
    {
        if (id is null)
            return View(new CategoryForm());

        var category = await _api.GetCategoryAsync(id.Value);

        return View(new CategoryForm { Name = category.Name, ColorHex = category.ColorHex });
    }

    [HttpPost]
    public Task<IActionResult> EditCategory(int? id, CategoryForm form) => SaveAsync(
        form,
        () => _api.SaveCategoryAsync(id, form),
        id is null ? "Kategori eklendi." : "Kategori güncellendi.",
        RedirectToAction(nameof(Categories)));

    [HttpPost]
    public Task<IActionResult> DeleteCategory(int id) => RunAsync(
        () => _api.DeleteCategoryAsync(id),
        "Kategori silindi.",
        RedirectToAction(nameof(Categories)));

    // ---------- Duyurular ----------

    [HttpGet]
    public async Task<IActionResult> Announcements() =>
        View(await _api.GetAnnouncementsAsync());

    [HttpGet]
    public async Task<IActionResult> EditAnnouncement(int? id)
    {
        if (id is null)
            return View(new AnnouncementForm());

        var announcement = await _api.GetAnnouncementAsync(id.Value);

        return View(new AnnouncementForm
        {
            Title = announcement.Title,
            Message = announcement.Message,
            LastDay = announcement.LastDay
        });
    }

    [HttpPost]
    public Task<IActionResult> EditAnnouncement(int? id, AnnouncementForm form) => SaveAsync(
        form,
        () => _api.SaveAnnouncementAsync(id, form),
        id is null ? "Duyuru yayınlandı." : "Duyuru güncellendi.",
        RedirectToAction(nameof(Announcements)));

    [HttpPost]
    public Task<IActionResult> DeleteAnnouncement(int id) => RunAsync(
        () => _api.DeleteAnnouncementAsync(id),
        "Duyuru kaldırıldı.",
        RedirectToAction(nameof(Announcements)));
}
