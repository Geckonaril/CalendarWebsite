using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Takvim.Api.Contracts;
using Takvim.Api.Data;
using Takvim.Web.Controllers;

namespace Takvim.Tests.Infrastructure;

/// <summary>
/// Uygulamanın tamamı: tarayıcı yerine geçen istemci → Takvim.Web →
/// Takvim.Api → PostgreSQL. İki uygulama da gerçek kodlarıyla, ağ yerine
/// bellek üzerinden konuşarak çalışır. Her test sınıfının kendi örneği vardır.
/// </summary>
public class TestApp : IAsyncLifetime
{
    public const string AdminEmail = "yonetici@test.local";
    public const string Password = "Deneme123";

    private TestDatabase _database = null!;

    public ApiFactory Api { get; private set; } = null!;

    public WebFactory Web { get; private set; } = null!;

    public DatabaseSwitch Database { get; } = new();

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        Api = new ApiFactory(_database.ConnectionString, Database, Settings);
        Web = new WebFactory(Api);
    }

    /// <summary>Sınıfa özel API ayarları, ör. deneme sınırı.</summary>
    protected virtual Dictionary<string, string> Settings => [];

    public async Task DisposeAsync()
    {
        await Web.DisposeAsync();
        await Api.DisposeAsync();
        await _database.DisposeAsync();
    }

    /// <summary>Yeni bir kullanıcı kaydeder ve onun adına istek atan istemciyi verir.</summary>
    public async Task<ApiUserClient> NewUserAsync(string name = "Deneme Kullanıcı")
    {
        var email = $"{Guid.NewGuid():N}@test.local";

        using var http = Api.CreateClient();
        using var response = await http.PostAsJsonAsync(
            "/api/account/register", new RegisterRequest(name, email, Password));
        response.EnsureSuccessStatusCode();

        return await LoginAsync(email);
    }

    public Task<ApiUserClient> LoginAsAdminAsync() => LoginAsync(AdminEmail);

    public async Task<ApiUserClient> LoginAsync(
        string email, string password = Password, bool rememberMe = false)
    {
        var http = Api.CreateClient();
        using var response = await http.PostAsJsonAsync(
            "/api/account/login", new LoginRequest(email, password, rememberMe));
        response.EnsureSuccessStatusCode();

        return new ApiUserClient(
            http, (await response.Content.ReadFromJsonAsync<LoginResponse>())!);
    }

    /// <summary>Kullanıcının rolünü yönetici panelindeki gibi değiştirir.</summary>
    public async Task SetRoleAsync(ApiUserClient admin, int userId, UserRole role) =>
        await admin.PutAsync<AdminUserResponse>(
            $"/api/admin/users/{userId}/role", new { role = role.ToString() });
}

public class ApiFactory(
    string connectionString, DatabaseSwitch database, Dictionary<string, string> settings)
    : WebApplicationFactory<AppDbContext>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.UseSetting("AdminSeed:Email", TestApp.AdminEmail);
        builder.UseSetting("AdminSeed:Password", TestApp.Password);
        builder.UseSetting("Auth:AttemptsPerMinute", "100000");
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "None");

        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>(options =>
                options.AddInterceptors(database)));
    }
}

public class WebFactory(ApiFactory api) : WebApplicationFactory<HomeController>
{
    /// <summary>Web ile API arasındaki bağlantıyı bozmak için.</summary>
    public ApiLink Link { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ApiTimeoutSeconds", "1");
        builder.UseSetting("Logging:LogLevel:Default", "None");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "None");

        builder.ConfigureTestServices(services => services
            .AddHttpClient("TakvimApi")
            .ConfigurePrimaryHttpMessageHandler(() => Link.Connect(api.Server.CreateHandler())));
    }
}
