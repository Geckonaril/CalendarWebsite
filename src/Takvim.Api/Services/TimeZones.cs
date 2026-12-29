namespace Takvim.Api.Services;

/// <summary>IANA saat dilimi yardımcıları.</summary>
public static class TimeZones
{
    public const string Default = "Europe/Istanbul";

    public static bool IsKnown(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);

    public static TimeZoneInfo Get(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            ? zone
            : TimeZoneInfo.Utc;

    public static DateTime ToLocal(this TimeZoneInfo zone, DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, zone);

    public static DateOnly ToLocalDate(this TimeZoneInfo zone, DateTime utc) =>
        DateOnly.FromDateTime(zone.ToLocal(utc));

    public static DateTime ToUtc(this TimeZoneInfo zone, DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        // Yaz saatine geçişte var olmayan saatler bir saat ileri alınır
        if (zone.IsInvalidTime(local))
            local = local.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
