using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Takvim.Api.Services.Recurrence;

public enum RecurrenceFrequency
{
    Daily,
    Weekly,
    Monthly,
    Yearly
}

/// <summary>
/// iCalendar (RFC 5545) RRULE standardının takvimde kullanılan alt kümesi.
/// Kural yalnızca günleri üretir; saat ve saat dilimi
/// <see cref="RecurrenceExpander"/> tarafından eklenir.
/// </summary>
/// <example>
/// FREQ=DAILY;INTERVAL=2             iki günde bir
/// FREQ=WEEKLY;BYDAY=MO,WE;COUNT=10  pazartesi ve çarşamba, 10 kez
/// FREQ=MONTHLY                      her ay başlangıçla aynı gün
/// FREQ=MONTHLY;BYDAY=-1FR           her ayın son cuması
/// FREQ=YEARLY;UNTIL=20301231        her yıl, 31.12.2030'a kadar
/// </example>
public sealed partial record RecurrenceRule
{
    public const int MaxCount = 730;
    public const int MaxInterval = 99;

    // RFC 5545 gün kodları (hafta pazartesi başlar)
    private static readonly string[] DayCodes =
        ["MO", "TU", "WE", "TH", "FR", "SA", "SU"];

    public required RecurrenceFrequency Frequency { get; init; }

    public int Interval { get; init; } = 1;

    /// <summary>Haftalık tekrarın günleri veya aylık tekrarın haftanın günü.</summary>
    public IReadOnlyList<DayOfWeek> DaysOfWeek { get; init; } = [];

    /// <summary>
    /// Aylık tekrarda ayın kaçıncı haftası (1-5, -1: son).
    /// Boşsa ayın aynı günü tekrarlanır.
    /// </summary>
    public int? WeekOfMonth { get; init; }

    /// <summary>İlk etkinlik dahil toplam tekrar sayısı.</summary>
    public int? Count { get; init; }

    /// <summary>Son tekrarın olabileceği gün (dahil).</summary>
    public DateOnly? Until { get; init; }

    /// <summary>Bitiş koşulu dışındaki kısım; iki kuralın deseni aynı mı diye bakmak için.</summary>
    public string Pattern => (this with { Count = null, Until = null }).ToString();

    public bool IsFinite => Count is not null || Until is not null;

    public static RecurrenceRule Parse(string text) =>
        TryParse(text, out var rule, out var error)
            ? rule
            : throw new FormatException(error);

    public static bool TryParse(
        string text,
        [NotNullWhen(true)] out RecurrenceRule? rule,
        [NotNullWhen(false)] out string? error)
    {
        rule = null;

        var parts = new Dictionary<string, string>();

        foreach (var part in text.Trim().ToUpperInvariant()
            .Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);

            if (pair.Length != 2 || !parts.TryAdd(pair[0], pair[1]))
            {
                error = $"Tekrar kuralı çözümlenemedi: {part}";
                return false;
            }
        }

        RecurrenceFrequency? frequency = parts.GetValueOrDefault("FREQ") switch
        {
            "DAILY" => RecurrenceFrequency.Daily,
            "WEEKLY" => RecurrenceFrequency.Weekly,
            "MONTHLY" => RecurrenceFrequency.Monthly,
            "YEARLY" => RecurrenceFrequency.Yearly,
            _ => null
        };

        if (frequency is null)
        {
            error = "FREQ; DAILY, WEEKLY, MONTHLY veya YEARLY olmalıdır.";
            return false;
        }

        var unknown = parts.Keys.Except(
            ["FREQ", "INTERVAL", "BYDAY", "COUNT", "UNTIL"]).FirstOrDefault();

        if (unknown is not null)
        {
            error = $"Desteklenmeyen tekrar kuralı alanı: {unknown}";
            return false;
        }

        var interval = 1;

        if (parts.TryGetValue("INTERVAL", out var intervalText) &&
            (!int.TryParse(intervalText, NumberStyles.None, CultureInfo.InvariantCulture, out interval) ||
             interval is < 1 or > MaxInterval))
        {
            error = $"INTERVAL 1 ile {MaxInterval} arasında olmalıdır.";
            return false;
        }

        if (!TryParseDays(frequency.Value, parts.GetValueOrDefault("BYDAY"),
            out var days, out var weekOfMonth, out error))
        {
            return false;
        }

        int? count = null;

        if (parts.TryGetValue("COUNT", out var countText))
        {
            if (!int.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
                value is < 1 or > MaxCount)
            {
                error = $"Tekrar sayısı 1 ile {MaxCount} arasında olmalıdır.";
                return false;
            }

            count = value;
        }

        DateOnly? until = null;

        if (parts.TryGetValue("UNTIL", out var untilText))
        {
            if (!DateOnly.TryParseExact(untilText, "yyyyMMdd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            {
                error = "UNTIL yyyyMMdd biçiminde olmalıdır.";
                return false;
            }

            until = value;
        }

        if (count is not null && until is not null)
        {
            error = "COUNT ve UNTIL birlikte kullanılamaz.";
            return false;
        }

        rule = new RecurrenceRule
        {
            Frequency = frequency.Value,
            Interval = interval,
            DaysOfWeek = days,
            WeekOfMonth = weekOfMonth,
            Count = count,
            Until = until
        };

        error = null;
        return true;
    }

    public override string ToString()
    {
        var parts = new List<string> { $"FREQ={Frequency.ToString().ToUpperInvariant()}" };

        if (Interval > 1)
            parts.Add($"INTERVAL={Interval}");

        if (DaysOfWeek.Count > 0)
        {
            var days = DaysOfWeek.Select(d => $"{WeekOfMonth}{DayCodes[MondayIndex(d)]}");
            parts.Add($"BYDAY={string.Join(',', days)}");
        }

        if (Count is not null)
            parts.Add($"COUNT={Count}");

        if (Until is not null)
            parts.Add($"UNTIL={Until.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}");

        return string.Join(';', parts);
    }

    /// <summary>
    /// Serinin [from, to] aralığındaki günlerini sırayla üretir.
    /// start, kuralın desenine uyan ilk gün olmalıdır.
    /// </summary>
    public IEnumerable<DateOnly> GetDates(DateOnly start, DateOnly from, DateOnly to)
    {
        var last = Until is { } until && until < to ? until : to;

        // COUNT varken saymak için baştan başlamak gerekir,
        // yoksa istenen aralığa doğrudan atlanır.
        var candidates = GetCandidates(start, Count is null ? from : start, last);
        var produced = 0;

        foreach (var date in candidates)
        {
            if (date < start)
                continue;

            if (date > last || ++produced > (Count ?? int.MaxValue))
                yield break;

            if (date >= from)
                yield return date;
        }
    }

    /// <summary>
    /// Desene uyan ilk günü bulur. Örneğin salı günü başlayan ama
    /// "her pazartesi" tekrarlanan etkinlik ilk pazartesiye alınır.
    /// </summary>
    public DateOnly AlignStart(DateOnly start)
    {
        if (Frequency == RecurrenceFrequency.Weekly)
        {
            while (!DaysOfWeek.Contains(start.DayOfWeek))
                start = start.AddDays(1);

            return start;
        }

        if (WeekOfMonth is null)
            return start;

        for (var month = new DateOnly(start.Year, start.Month, 1); ; month = month.AddMonths(1))
        {
            if (FindInMonth(month.Year, month.Month, start.Day) is { } date && date >= start)
                return date;
        }
    }

    /// <summary>Art arda iki tekrar arasındaki en az gün sayısı.</summary>
    public int ShortestGapDays => Frequency switch
    {
        RecurrenceFrequency.Daily => Interval,
        RecurrenceFrequency.Weekly => DaysOfWeek
            .Select(MondayIndex)
            .Zip(DaysOfWeek.Skip(1).Select(MondayIndex), (day, next) => next - day)
            // Haftanın son gününden, sıradaki haftanın ilk gününe
            .Append(7 * Interval - MondayIndex(DaysOfWeek[^1]) + MondayIndex(DaysOfWeek[0]))
            .Min(),
        RecurrenceFrequency.Monthly => 28 * Interval,
        _ => 365 * Interval
    };

    /// <summary>Seri başka bir güne taşındığında kuralı yeni güne uyarlar.</summary>
    public RecurrenceRule MoveBy(int days, DateOnly newStart)
    {
        var moved = this with { Until = Until?.AddDays(days) };

        if (WeekOfMonth is not null)
        {
            var isLastWeek = newStart.Day >
                DateTime.DaysInMonth(newStart.Year, newStart.Month) - 7;

            return moved with
            {
                DaysOfWeek = [newStart.DayOfWeek],
                WeekOfMonth = WeekOfMonth == -1 && isLastWeek
                    ? -1
                    : (newStart.Day - 1) / 7 + 1
            };
        }

        return moved with
        {
            DaysOfWeek = SortDays(DaysOfWeek.Select(
                d => (DayOfWeek)(((int)d + days % 7 + 7) % 7)))
        };
    }

    private IEnumerable<DateOnly> GetCandidates(DateOnly start, DateOnly from, DateOnly to)
    {
        if (Frequency == RecurrenceFrequency.Daily)
        {
            var skip = Math.Max(0, (from.DayNumber - start.DayNumber) / Interval);

            for (var day = start.DayNumber + skip * Interval; day <= to.DayNumber; day += Interval)
                yield return DateOnly.FromDayNumber(day);
        }
        else if (Frequency == RecurrenceFrequency.Weekly)
        {
            var step = 7 * Interval;
            var firstMonday = start.DayNumber - MondayIndex(start.DayOfWeek);
            var skip = Math.Max(0, (from.DayNumber - firstMonday) / step);

            for (var monday = firstMonday + skip * step; monday <= to.DayNumber; monday += step)
            {
                foreach (var day in DaysOfWeek)
                    yield return DateOnly.FromDayNumber(monday + MondayIndex(day));
            }
        }
        else
        {
            var step = Frequency == RecurrenceFrequency.Monthly ? Interval : 12 * Interval;
            var first = MonthNumber(start);
            var skip = Math.Max(0, (MonthNumber(from) - first) / step);

            for (var month = first + skip * step; month <= MonthNumber(to); month += step)
            {
                // Ayda karşılığı olmayan günler (31 Nisan, 29 Şubat...) atlanır
                if (FindInMonth(month / 12, month % 12 + 1, start.Day) is { } date)
                    yield return date;
            }
        }
    }

    private DateOnly? FindInMonth(int year, int month, int day)
    {
        var daysInMonth = DateTime.DaysInMonth(year, month);

        if (WeekOfMonth is not { } week)
            return day <= daysInMonth ? new DateOnly(year, month, day) : null;

        if (week == -1)
        {
            var last = new DateOnly(year, month, daysInMonth);
            return last.AddDays(-((last.DayOfWeek - DaysOfWeek[0] + 7) % 7));
        }

        var first = new DateOnly(year, month, 1);
        var date = first.AddDays(
            (DaysOfWeek[0] - first.DayOfWeek + 7) % 7 + 7 * (week - 1));

        return date.Month == month ? date : null;
    }

    private static bool TryParseDays(
        RecurrenceFrequency frequency,
        string? text,
        out IReadOnlyList<DayOfWeek> days,
        out int? weekOfMonth,
        [NotNullWhen(false)] out string? error)
    {
        days = [];
        weekOfMonth = null;
        error = null;

        if (frequency is RecurrenceFrequency.Daily or RecurrenceFrequency.Yearly)
        {
            error = text is null ? null : "BYDAY yalnızca haftalık ve aylık tekrarda kullanılabilir.";
            return error is null;
        }

        if (text is null)
        {
            error = frequency == RecurrenceFrequency.Weekly
                ? "Haftalık tekrar için en az bir gün seçilmelidir."
                : null;
            return error is null;
        }

        var matches = text.Split(',').Select(x => DayPattern().Match(x)).ToList();

        if (matches.Any(m => !m.Success))
        {
            error = $"BYDAY çözümlenemedi: {text}";
            return false;
        }

        days = SortDays(matches.Select(m =>
            (DayOfWeek)((Array.IndexOf(DayCodes, m.Groups["day"].Value) + 1) % 7)));

        if (frequency == RecurrenceFrequency.Weekly)
        {
            if (matches.Any(m => m.Groups["week"].Success))
                error = "Haftalık tekrarda günün başına sayı yazılamaz.";

            return error is null;
        }

        if (matches.Count != 1 || !matches[0].Groups["week"].Success)
        {
            error = "Aylık tekrarda tek bir gün, haftasıyla birlikte yazılmalıdır (ör. 2TU, -1FR).";
            return false;
        }

        weekOfMonth = int.Parse(
            matches[0].Groups["week"].Value, CultureInfo.InvariantCulture);

        return true;
    }

    private static List<DayOfWeek> SortDays(IEnumerable<DayOfWeek> days) =>
        days.Distinct().OrderBy(MondayIndex).ToList();

    private static int MondayIndex(DayOfWeek day) => ((int)day + 6) % 7;

    private static int MonthNumber(DateOnly date) => date.Year * 12 + date.Month - 1;

    [GeneratedRegex("^(?<week>[1-5]|-1)?(?<day>MO|TU|WE|TH|FR|SA|SU)$")]
    private static partial Regex DayPattern();
}
