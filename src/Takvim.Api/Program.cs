using Npgsql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Takvim.Api.Data;
using Takvim.Api.Infrastructure;
using Takvim.Api.Models;
using Takvim.Api.OpenApi;
using Takvim.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureLimits();

// Controller ve OpenAPI
builder.Services
    .AddControllers(options =>
        options.ModelBindingMessageProvider.UseTurkish())
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = TurkishValidation.CreateResponse;

        foreach (var (statusCode, error) in options.ClientErrorMapping)
            error.Title = Problems.TitleOf(statusCode);
    });
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// Hatalar her zaman ProblemDetails (JSON) olarak döner
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// Uygulama servisleri
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<EventSearchService>();
builder.Services.AddScoped<CalendarExportService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<AdminUserService>();
builder.Services.AddScoped<AnnouncementService>();

// PostgreSQL bağlantısı
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Veritabanı bağlantısı bulunamadı. ConnectionStrings:DefaultConnection " +
        "ayarını docs/KURULUM.md dosyasındaki gibi girin.");
}

builder.Services.AddDbContextPool<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// ASP.NET Core Identity
builder.Services
    .AddIdentity<AppUser, IdentityRole<int>>(options =>
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(10);

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddErrorDescriber<TurkishIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = PasswordReset.Lifetime);

// JWT (Web uygulaması ve Swagger API'ye Bearer token ile erişir)
var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>() ?? new JwtOptions();

if (jwtOptions.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key yapılandırılmamış veya 32 karakterden kısa.");
}

builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection(JwtOptions.SectionName));

builder.Services.AddSingleton<TokenService>();

// AddIdentity varsayılan şemayı çerez yapar; API için JWT'ye çeviriyoruz.
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        // Rol ve hesap durumu her istekte veritabanından yenilenir
        options.EventsType = typeof(SessionEvents);

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwtOptions.GetSigningKey(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

builder.Services.AddScoped<SessionEvents>();

// Açıkça [AllowAnonymous] denmeyen her adres giriş ister
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

builder.Services.AddAuthRateLimit(builder.Configuration);

var app = builder.Build();

// İstekler Web uygulamasından geldiği için kullanıcının IP adresi
// X-Forwarded-For başlığındadır; yalnızca aynı makinedeki Web'e güvenilir.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor
});

app.UseApiHeaders();
app.UseExceptionHandler(_ => { });

// Eşleşmeyen adres ve desteklenmeyen yöntem gibi gövdesiz hatalar
app.UseStatusCodePages(context => Problems.WriteAsync(
    context.HttpContext, context.HttpContext.Response.StatusCode));

// OpenAPI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();

    // Swagger UI: http://localhost:5055/swagger
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Takvim+ API v1");
        options.DocumentTitle = "Takvim+ API";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// PostgreSQL bağlantı kontrolü
app.MapGet("/api/health/database", async (
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var connectionString =
        configuration.GetConnectionString("DefaultConnection");

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return Results.Problem(
            "Veritabanı bağlantısı yapılandırılmamış.",
            statusCode: 503);
    }

    try
    {
        await using var connection =
            new NpgsqlConnection(connectionString);

        await connection.OpenAsync();

        await using var command =
            new NpgsqlCommand("SELECT 1", connection);

        var result = await command.ExecuteScalarAsync();

        if (Convert.ToInt32(result) != 1)
        {
            return Results.Problem(
                "Veritabanı sorgusu başarısız.",
                statusCode: 503);
        }

        return Results.Ok(new
        {
            status = "healthy",
            database = "connected"
        });
    }
    catch (Exception ex)
    {
        logger.LogError(
            ex, "Veritabanı bağlantısı başarısız.");

        return Results.Problem(
            "Veritabanına bağlanılamadı.",
            statusCode: 503);
    }
}).AllowAnonymous();

await app.PrepareDatabaseAsync();

app.Run();
