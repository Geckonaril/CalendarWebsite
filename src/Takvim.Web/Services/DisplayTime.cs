using System.Globalization;

namespace Takvim.Web.Services;

/// <summary>API'den UTC gelen zamanları Türkiye saatiyle yazar.</summary>
public static class DisplayTime
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    /// <summary>"30 Aralık 2026 17:05"</summary>
    public static string ToDisplay(this DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone)
            .ToString("d MMMM yyyy HH:mm", Turkish);

    /// <summary>"30 Aralık 2026"</summary>
    public static string ToDisplayDay(this DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone)).ToDisplay();

    public static string ToDisplay(this DateOnly day) =>
        day.ToString("d MMMM yyyy", Turkish);
}
