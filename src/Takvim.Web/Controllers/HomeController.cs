using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Takvim.Web.Models;

namespace Takvim.Web.Controllers;

public class HomeController : Controller
{
    /// <summary>Takvim uygulaması. Görünüm ve tarih adres satırından okunur.</summary>
    public IActionResult Index() => View();

    /// <summary>
    /// Sunucu hatalarında ve içeriği boş hata yanıtlarında (404 gibi) gösterilen
    /// sayfa. Durum kodu değişmez.
    /// </summary>
    [AllowAnonymous]
    public IActionResult Error(int? code) => View(code switch
    {
        StatusCodes.Status404NotFound => new ErrorPage(
            "Sayfa bulunamadı",
            "Adres yanlış yazılmış veya sayfa kaldırılmış olabilir."),

        // Eskiden açık kalan veya başka hesapla girilen sekmedeki form
        StatusCodes.Status400BadRequest => new ErrorPage(
            "Bu sayfanın süresi doldu",
            "Güvenliğin için işlem yapılmadı. Sayfayı yeniden açıp tekrar dene."),

        _ => new ErrorPage(
            "Bir sorun oluştu",
            "İsteğin tamamlanamadı. Sayfayı yenilemeyi dene; sorun sürerse biraz sonra tekrar gel.",
            Activity.Current?.Id ?? HttpContext.TraceIdentifier)
    });
}
