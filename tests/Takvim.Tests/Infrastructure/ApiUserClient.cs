using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;

namespace Takvim.Tests.Infrastructure;

/// <summary>Oturum açmış bir kullanıcı adına API'ye istek atar.</summary>
public class ApiUserClient
{
    private readonly HttpClient _http;

    public ApiUserClient(HttpClient http, LoginResponse login)
    {
        _http = http;
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);

        Id = login.Id;
        Email = login.Email;
        Session = login;
    }

    public int Id { get; }

    public string Email { get; }

    public LoginResponse Session { get; }

    // ---------- İstekler ----------

    public Task<HttpResponseMessage> SendAsync(string method, string path, object? body = null) =>
        _http.SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType())
        });

    public Task<T> GetAsync<T>(string path) =>
        ReadAsync<T>("GET", path, null, HttpStatusCode.OK);

    public Task<T> PostAsync<T>(string path, object body) =>
        ReadAsync<T>("POST", path, body, HttpStatusCode.Created);

    public Task<T> PutAsync<T>(string path, object body) =>
        ReadAsync<T>("PUT", path, body, HttpStatusCode.OK);

    public async Task DeleteAsync(string path) =>
        await ExpectAsync(HttpStatusCode.NoContent, "DELETE", path);

    /// <summary>İsteğin verilen durum koduyla sonuçlandığını doğrular.</summary>
    public async Task<string> ExpectAsync(
        HttpStatusCode expected, string method, string path, object? body = null)
    {
        using var response = await SendAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == expected,
            $"{method} {path}: {(int)expected} beklenirken {(int)response.StatusCode} döndü. {text}");

        return text;
    }

    /// <summary>İstek reddedilmeli; hata yanıtını döndürür.</summary>
    public async Task<ValidationProblemDetails> FailAsync(
        HttpStatusCode expected, string method, string path, object? body = null)
    {
        using var response = await SendAsync(method, path, body);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        return (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
    }

    private async Task<T> ReadAsync<T>(
        string method, string path, object? body, HttpStatusCode expected)
    {
        using var response = await SendAsync(method, path, body);

        Assert.True(response.StatusCode == expected,
            $"{method} {path}: {await response.Content.ReadAsStringAsync()}");

        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    // ---------- Etkinlikler ----------

    public Task<EventResponse> AddEventAsync(EventRequest request) =>
        PostAsync<EventResponse>("/api/events", request);

    public Task<List<EventResponse>> ListAsync(string from, string to) =>
        GetAsync<List<EventResponse>>($"/api/events?from={from}T00:00:00Z&to={to}T00:00:00Z");
}

public static class TestEvents
{
    /// <summary>Türkiye saatiyle verilen günde bir saatlik etkinlik.</summary>
    public static EventRequest At(string start, string title = "Ders", string? rule = null) => new()
    {
        Title = title,
        StartAtUtc = Utc(start),
        EndAtUtc = Utc(start).AddHours(1),
        RecurrenceRule = rule
    };

    /// <summary>"2027-01-04 10:00" (Türkiye) → UTC</summary>
    public static DateTime Utc(string local) =>
        DateTime.SpecifyKind(
            DateTime.ParseExact(local, "yyyy-MM-dd HH:mm", null).AddHours(-3), DateTimeKind.Utc);

    /// <summary>Ekrandaki etkinliği düzenlerken gönderilen istek.</summary>
    public static EventRequest ToRequest(this EventResponse ev) => new()
    {
        Title = ev.Title,
        Description = ev.Description,
        Location = ev.Location,
        StartAtUtc = ev.StartAtUtc,
        EndAtUtc = ev.EndAtUtc,
        IsAllDay = ev.IsAllDay,
        TimeZoneId = ev.TimeZoneId,
        CalendarId = ev.CalendarId,
        CategoryId = ev.CategoryId,
        ColorHex = ev.ColorHex,
        RecurrenceRule = ev.RecurrenceRule
    };

    /// <summary>"01-04 10:00 Ders" biçiminde özet (Türkiye saati).</summary>
    public static List<string> Summarize(this IEnumerable<EventResponse> events) =>
        events.Select(e => $"{e.StartAtUtc.AddHours(3):MM-dd HH:mm} {e.Title}").ToList();
}
