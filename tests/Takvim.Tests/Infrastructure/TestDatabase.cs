using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Takvim.Api.Data;

namespace Takvim.Tests.Infrastructure;

/// <summary>
/// Testlere özel, geçici PostgreSQL veritabanı. Test sınıfı başlarken
/// oluşturulur, bitince silinir; takvim_db'ye hiç dokunulmaz.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private const string Prefix = "takvim_test_";

    private readonly string _serverConnection;
    private readonly string _name;

    private TestDatabase(string serverConnection, string name)
    {
        _serverConnection = serverConnection;
        _name = name;

        ConnectionString = new NpgsqlConnectionStringBuilder(serverConnection)
        {
            Database = name,
            Pooling = true,
            MaxPoolSize = 20
        }.ConnectionString;
    }

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase(
            ReadServerConnection(), Prefix + Guid.NewGuid().ToString("N")[..12]);

        // Türkçe dil kuralı bilerek seçilir: "I" harfi orada "ı" olur ve
        // aramanın sunucunun diline bağlı kalmadığı ancak böyle görülür
        await database.ExecuteOnServerAsync(
            $"CREATE DATABASE {database._name} TEMPLATE template0 " +
            "ENCODING 'UTF8' LOCALE_PROVIDER icu ICU_LOCALE 'tr-TR'");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(database.ConnectionString)
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();

        return database;
    }

    /// <summary>
    /// Sunucu bilgisi TAKVIM_TEST_CONNECTION ortam değişkeninden, yoksa
    /// API'nin User Secrets'ındaki bağlantıdan alınır; yalnızca sunucu ve
    /// kullanıcı kullanılır, veritabanı adı kullanılmaz.
    /// </summary>
    private static string ReadServerConnection()
    {
        var connection =
            Environment.GetEnvironmentVariable("TAKVIM_TEST_CONNECTION")
            ?? new ConfigurationBuilder()
                .AddUserSecrets<AppDbContext>()
                .Build()
                .GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "PostgreSQL bağlantısı bulunamadı. API'nin User Secrets'ına " +
                "ConnectionStrings:DefaultConnection yazın veya " +
                "TAKVIM_TEST_CONNECTION ortam değişkenini tanımlayın.");

        return new NpgsqlConnectionStringBuilder(connection)
        {
            Database = "postgres",
            Pooling = false
        }.ConnectionString;
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_serverConnection);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
            NpgsqlConnection.ClearPool(connection);

        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");
    }
}
