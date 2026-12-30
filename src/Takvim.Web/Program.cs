
using System.IO.Compression;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;
using Takvim.Web.Infrastructure;
using Takvim.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 64 * 1024;
});

// MVC
builder.Services.AddControllersWithViews();

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Takvimin isteklerinde gövdesiz 400 yalnızca güvenlik anahtarı eskiyince
    // oluşur, ör. başka sekmede farklı hesapla girilmişse
    options.ClientErrorMapping[StatusCodes.Status400BadRequest].Title =
        "Bu sayfanın süresi doldu. Sayfayı yenileyip tekrar dene.";
});

// Etkinlik listeleri JSON'dur ve onda birinin altına iner. HTTPS'te
// sıkıştırma yalnızca gizli anahtar içermeyen bu yanıtlarda açıktır (BREACH).
// "Fastest" düzeyi parça parça gelen yanıtı ayrı ayrı sıkıştırıp az küçültür.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ["application/json"];
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Optimal);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Optimal);

// Web API bağlantısı (oturumdaki JWT otomatik eklenir)
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ApiTokenHandler>();
builder.Services.AddTransient<ApiConnectionHandler>();

builder.Services
    .AddHttpClient("TakvimApi", client =>
    {
        client.BaseAddress = new Uri(
            builder.Configuration["ApiBaseUrl"]
            ?? "http://localhost:5055");
    })
    .AddHttpMessageHandler<ApiTokenHandler>()
    .AddHttpMessageHandler<ApiConnectionHandler>();

builder.Services.AddScoped<AccountApiClient>();
builder.Services.AddScoped<AdminApiClient>();

// AJAX istekleri antiforgery token'ı bu başlıkla gönderir
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

// Kullanıcı oturumu
builder.Services
    .AddAuthentication("WebCookie")
    .AddCookie("WebCookie", options =>
    {
        options.Cookie.Name = "TakvimPlus.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        options.ExpireTimeSpan = TimeSpan.FromHours(8);

        // Rol ve hesap durumu her sayfada API'den yenilenir
        options.EventsType = typeof(SessionCookieEvents);
    });

builder.Services.AddScoped<SessionCookieEvents>();

// Açıkça [AllowAnonymous] denmeyen her sayfa giriş ister
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

var app = builder.Build();

// HTTP Pipeline
app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseResponseCompression();

// Boş 404 ve 400 yanıtları yerine açıklama sayfası; takvimin isteklerine
// (/api) sayfa değil JSON döner
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    pages => pages.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}"));

// Çerezler JavaScript'e kapalıdır; yayında yalnızca HTTPS ile gönderilir
app.UseCookiePolicy(new CookiePolicyOptions
{
    HttpOnly = HttpOnlyPolicy.Always,
    MinimumSameSitePolicy = SameSiteMode.Lax,
    Secure = app.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always
});

// Tarihler ve büyük/küçük harf dönüşümleri sunucunun diline göre değişmesin
app.UseRequestLocalization("tr-TR");

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();

// Sayfalardaki stil ve betikler sürümlü adresleriyle yazılır (site.a1b2c3.css)
app.MapControllers().WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
