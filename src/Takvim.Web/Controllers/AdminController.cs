using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Takvim.Web.Models;
using Takvim.Web.Services;

namespace Takvim.Web.Controllers;

/// <summary>
/// Yönetici paneli. Sayfalar sunucuda hazırlanır; veriler API'nin yalnızca
/// yöneticilere açık adreslerinden gelir.
/// </summary>
[Authorize(Roles = "Admin")]
[AutoValidateAntiforgeryToken]
public class AdminController : Controller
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

    // ---------- Ortak akışlar ----------

    /// <summary>İşlemi yapar, sonucunu yönlendirilen sayfada bildirir.</summary>
    private async Task<IActionResult> RunAsync(
        Func<Task> action, string success, IActionResult next)
    {
        try
        {
            await action();
            TempData["Success"] = success;
        }
        catch (ApiRequestException ex) when (ex.StatusCode is
            HttpStatusCode.Conflict or HttpStatusCode.NotFound)
        {
            TempData["Error"] = ex.Message;
        }

        return next;
    }

    /// <summary>Formu kaydeder; hata varsa ilgili alanların altında gösterir.</summary>
    private async Task<IActionResult> SaveAsync(
        object form, Func<Task> save, string success, IActionResult next)
    {
        if (!ModelState.IsValid)
            return View(form);

        try
        {
            return await RunAsync(save, success, next);
        }
        catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            foreach (var (field, messages) in ex.Errors)
                ModelState.AddModelError(field, messages[0]);

            return View(form);
        }
    }

    // ---------- API hataları ----------

    /// <summary>
    /// Sayfa hazırlanırken oluşan API hatalarını karşılar: oturum bittiyse
    /// girişe, yetki alındıysa erişim engeli sayfasına gidilir.
    /// </summary>
    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        IActionResult? result = executed.Exception switch
        {
            ApiRequestException { StatusCode: HttpStatusCode.Unauthorized } ex =>
                await SignOutAsync(ex.Reason),

            ApiRequestException { StatusCode: HttpStatusCode.Forbidden } =>
                RedirectToAction("AccessDenied", "Account"),

            ApiRequestException { StatusCode: HttpStatusCode.NotFound } ex =>
                BackToPanel(ex.Message),

            ApiRequestException { StatusCode: HttpStatusCode.BadRequest } ex =>
                BackToPanel(ex.Message),

            HttpRequestException => View("Unavailable"),

            _ => null
        };

        if (result is not null)
        {
            executed.Result = result;
            executed.ExceptionHandled = true;
        }
    }

    private async Task<IActionResult> SignOutAsync(string? reason)
    {
        await HttpContext.SignOutAsync("WebCookie");
        return RedirectToAction("Login", "Account", new { reason });
    }

    private RedirectToActionResult BackToPanel(string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}
