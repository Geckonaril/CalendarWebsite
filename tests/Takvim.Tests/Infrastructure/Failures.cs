using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Takvim.Tests.Infrastructure;

/// <summary>Veritabanı sunucusunun kapanmasını canlandırır.</summary>
public class DatabaseSwitch : DbConnectionInterceptor
{
    public bool IsDown { get; set; }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData,
        InterceptionResult result, CancellationToken cancellationToken = default) =>
        IsDown
            ? throw new NpgsqlException(
                "Failed to connect", new SocketException((int)SocketError.ConnectionRefused))
            : ValueTask.FromResult(result);
}

public enum LinkState
{
    Up,

    /// <summary>API kapalı: bağlantı hemen reddedilir.</summary>
    Refused,

    /// <summary>API donmuş: bağlantı kurulur ama yanıt gelmez.</summary>
    Hanging
}

/// <summary>Web uygulamasının API'ye bağlantısı.</summary>
public class ApiLink
{
    public LinkState State { get; set; }

    public HttpMessageHandler Connect(HttpMessageHandler api) => new Handler(this, api);

    private class Handler(ApiLink link, HttpMessageHandler api) : DelegatingHandler(api)
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (link.State == LinkState.Refused)
                throw new HttpRequestException("Connection refused");

            if (link.State == LinkState.Hanging)
                await Task.Delay(Timeout.Infinite, cancellationToken);

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
