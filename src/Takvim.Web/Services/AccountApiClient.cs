using Takvim.Web.Models;

namespace Takvim.Web.Services;

/// <summary>Giriş, kayıt ve Hesabım sayfalarının API istemcisi.</summary>
public class AccountApiClient : ApiClient
{
    public AccountApiClient(IHttpClientFactory http)
        : base(http, "/api/")
    {
    }

    public Task RegisterAsync(RegisterForm form) =>
        SendAsync(HttpMethod.Post, "account/register",
            new { form.Name, form.Email, form.Password });

    public Task<ApiSession> LoginAsync(LoginForm form) =>
        SendAsync<ApiSession>(HttpMethod.Post, "account/login", form);

    public Task RenameAsync(string name) =>
        SendAsync(HttpMethod.Put, "account/me", new { name });

    /// <summary>Eski oturumlar kapanır; bu oturum dönen token ile sürer.</summary>
    public Task<ApiSession> ChangePasswordAsync(ChangePasswordForm form) =>
        SendAsync<ApiSession>(HttpMethod.Put, "account/password",
            new { form.CurrentPassword, form.NewPassword });

    public Task ResetPasswordAsync(ResetPasswordForm form) =>
        SendAsync(HttpMethod.Post, "account/password-reset",
            new { form.UserId, form.Code, form.NewPassword });

    public Task DeleteAsync(string password) =>
        SendAsync(HttpMethod.Post, "account/delete", new { password });

    public Task<List<CalendarSummary>> GetCalendarsAsync() =>
        GetAsync<List<CalendarSummary>>("calendars");

    /// <summary>Takvimlerin .ics dosyası; id yoksa hepsi tek dosyada.</summary>
    public async Task<CalendarFile> ExportAsync(int? calendarId)
    {
        using var response = await RequestAsync(
            HttpMethod.Get, $"calendars/export?calendarId={calendarId}");

        return new CalendarFile(
            response.Content.Headers.ContentDisposition?.FileName ?? "takvim.ics",
            await response.Content.ReadAsByteArrayAsync());
    }
}
