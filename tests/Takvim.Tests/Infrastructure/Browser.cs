using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Takvim.Tests.Infrastructure;

public record Page(HttpStatusCode Status, string Text, HttpResponseMessage Response)
{
    /// <summary>Yönlendirme varsa hedefi (yol ve sorgu).</summary>
    public string? RedirectsTo =>
        Response.Headers.Location is not { } to ? null
            : to.IsAbsoluteUri ? to.PathAndQuery : to.OriginalString;

    public string? Header(string name) =>
        Response.Headers.TryGetValues(name, out var values) ? string.Join(",", values)
            : Response.Content.Headers.TryGetValues(name, out values) ? string.Join(",", values)
                : null;
}

/// <summary>
/// Tarayıcı gibi davranır: çerezleri saklar, formlardaki güvenlik anahtarını
/// geri gönderir. Yönlendirmeler görülebilsin diye kendiliğinden izlenmez.
/// </summary>
public class Browser(WebFactory web)
{
    private static readonly Regex TokenField = new(
        """name="__RequestVerificationToken"[^>]*value="([^"]+)""");

    private readonly HttpClient _http = web.CreateClient(
        new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public async Task<Page> SendAsync(HttpRequestMessage request)
    {
        var response = await _http.SendAsync(request);
        var text = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        return new Page(response.StatusCode, text, response);
    }

    public Task<Page> OpenAsync(string path) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    /// <summary>formPage'i açıp formu doldurur ve action'a gönderir.</summary>
    public async Task<Page> SubmitAsync(
        string formPage, string action, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await ReadTokenAsync(formPage);

        return await SendAsync(new HttpRequestMessage(HttpMethod.Post, action)
        {
            Content = new FormUrlEncodedContent(fields)
        });
    }

    public async Task<string> ReadTokenAsync(string page) =>
        TokenField.Match((await OpenAsync(page)).Text).Groups[1].Value;

    /// <summary>Formun kendi adresine gönderildiği sayfalar.</summary>
    public Task<Page> SubmitAsync(string page, Dictionary<string, string> fields) =>
        SubmitAsync(page, page, fields);

    public Task<Page> LoginAsync(string email, string password = TestApp.Password, string query = "") =>
        SubmitAsync("/Account/Login", "/Account/Login" + query,
            new() { ["Email"] = email, ["Password"] = password });

    /// <summary>Takvim ekranındaki JavaScript'in attığı istek.</summary>
    public async Task<Page> FetchAsync(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : System.Net.Http.Json.JsonContent.Create(body, body.GetType())
        };

        if (request.Content is not null)
            await request.Content.LoadIntoBufferAsync(); // Content-Length yazılsın

        if (method != HttpMethod.Get)
            request.Headers.Add("RequestVerificationToken", await ReadTokenAsync("/"));

        return await SendAsync(request);
    }
}
