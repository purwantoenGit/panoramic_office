using System.Globalization;

namespace PanoramicAdmin.Models;

public enum RecurrenceFrequency { Daily, Weekly, Monthly, Yearly }

public enum RecurrenceEnd { Never, Count, Date }

/// <summary>Bagian agenda berulang yang diubah: kejadian ini saja, ini dan seterusnya, atau seluruh seri.</summary>
public enum AgendaScope { This, Following, All }

/// <summary>
/// Aturan ulang gaya Outlook. <see cref="DaysOfWeek"/> adalah bitmask (bit ke-n = hari ke-n pada
/// <see cref="DayOfWeek"/>, Minggu = 0). Bulanan memakai <see cref="DayOfMonth"/> atau
/// <see cref="WeekOfMonth"/> (1-4, 5 = terakhir) dengan <see cref="Weekday"/>.
/// </summary>
public sealed record RecurrenceRule(
    RecurrenceFrequency Frequency, int Interval, int DaysOfWeek, int? DayOfMonth, int? WeekOfMonth,
    DayOfWeek? Weekday, RecurrenceEnd End, DateOnly? EndDate, int? Count);

/// <summary>Template agenda berulang beserta aturannya (tabel dbo.pano_agenda_series).</summary>
public sealed class AgendaSeries
{
    public int Id { get; set; }
    public string Organizer { get; set; } = string.Empty;
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public bool IsRoutine { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public RecurrenceFrequency Frequency { get; set; }
    public int Interval { get; set; } = 1;
    public int DaysOfWeek { get; set; }
    public int? DayOfMonth { get; set; }
    public int? WeekOfMonth { get; set; }
    public DayOfWeek? Weekday { get; set; }
    public RecurrenceEnd EndType { get; set; }
    public DateOnly? EndDate { get; set; }
    public int? OccurrenceCount { get; set; }

    public RecurrenceRule Rule
    {
        get => new(Frequency, Interval, DaysOfWeek, DayOfMonth, WeekOfMonth, Weekday, EndType, EndDate, OccurrenceCount);
        set
        {
            Frequency = value.Frequency;
            Interval = value.Interval;
            DaysOfWeek = value.DaysOfWeek;
            DayOfMonth = value.DayOfMonth;
            WeekOfMonth = value.WeekOfMonth;
            Weekday = value.Weekday;
            EndType = value.End;
            EndDate = value.EndDate;
            OccurrenceCount = value.Count;
        }
    }
}

/// <summary>Kejadian seri yang dihapus atau diubah sendiri ("hanya agenda ini").</summary>
public sealed class AgendaException
{
    public int Id { get; set; }
    public int SeriesId { get; set; }
    public DateOnly OriginalDate { get; set; }
    public bool IsDeleted { get; set; }
    public DateOnly? NewDate { get; set; }
    public string? Organizer { get; set; }
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
    public bool? IsRoutine { get; set; }
    public string? Name { get; set; }
    public string? Audience { get; set; }
    public string? Location { get; set; }
}

public static class AgendaRecurrence
{
    private const int MaxIterations = 5000;
    private static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");
    private static readonly string[] Ordinals = ["pertama", "kedua", "ketiga", "keempat", "terakhir"];

    public static int Bit(DayOfWeek day) => 1 << (int)day;

    /// <summary>Tanggal kejadian dalam rentang [from, to], urut naik.</summary>
    public static IEnumerable<DateOnly> Dates(DateOnly startDate, RecurrenceRule rule, DateOnly from, DateOnly to)
    {
        var last = rule.End == RecurrenceEnd.Date && rule.EndDate is { } end && end < to ? end : to;
        var count = 0;
        foreach (var date in Generate(startDate, rule))
        {
            if (date > last) yield break;
            if (rule.End == RecurrenceEnd.Count && rule.Count is { } max && ++count > max) yield break;
            if (date >= from) yield return date;
        }
    }

    private static IEnumerable<DateOnly> Generate(DateOnly start, RecurrenceRule rule)
    {
        var interval = Math.Clamp(rule.Interval, 1, 99);
        switch (rule.Frequency)
        {
            case RecurrenceFrequency.Daily:
                for (var i = 0; i < MaxIterations; i++) yield return start.AddDays(i * interval);
                break;

            case RecurrenceFrequency.Weekly:
                var mask = rule.DaysOfWeek == 0 ? Bit(start.DayOfWeek) : rule.DaysOfWeek;
                var firstMonday = start.AddDays(-(((int)start.DayOfWeek + 6) % 7));
                for (var week = 0; week < MaxIterations; week++)
                {
                    var monday = firstMonday.AddDays(week * 7 * interval);
                    for (var offset = 0; offset < 7; offset++)
                    {
                        var date = monday.AddDays(offset);
                        if (date >= start && (mask & Bit(date.DayOfWeek)) != 0) yield return date;
                    }
                }

                break;

            case RecurrenceFrequency.Monthly:
                for (var month = 0; month < MaxIterations; month++)
                {
                    var first = new DateOnly(start.Year, start.Month, 1).AddMonths(month * interval);
                    var date = rule.WeekOfMonth is { } nth && rule.Weekday is { } weekday
                        ? NthWeekday(first, nth, weekday)
                        : ClampDay(first, rule.DayOfMonth ?? start.Day);
                    if (date >= start) yield return date;
                }

                break;

            default:
                for (var year = 0; year < MaxIterations && start.Year + (year * interval) < 9999; year++)
                {
                    yield return ClampDay(new DateOnly(start.Year + (year * interval), start.Month, 1), start.Day);
                }

                break;
        }
    }

    private static DateOnly ClampDay(DateOnly firstOfMonth, int day) =>
        firstOfMonth.AddDays(Math.Min(day, DateTime.DaysInMonth(firstOfMonth.Year, firstOfMonth.Month)) - 1);

    private static DateOnly NthWeekday(DateOnly firstOfMonth, int nth, DayOfWeek weekday)
    {
        if (nth >= 5)
        {
            var last = firstOfMonth.AddDays(DateTime.DaysInMonth(firstOfMonth.Year, firstOfMonth.Month) - 1);
            return last.AddDays(-(((int)last.DayOfWeek - (int)weekday + 7) % 7));
        }

        var offset = ((int)weekday - (int)firstOfMonth.DayOfWeek + 7) % 7;
        return firstOfMonth.AddDays(offset + (7 * (nth - 1)));
    }

    /// <summary>Kalimat ringkasan, misalnya "Setiap minggu pada hari Rabu, mulai 16 Des 2026, sampai 31 Des 2027".</summary>
    public static string Describe(DateOnly start, RecurrenceRule rule, bool includeStart = true)
    {
        var interval = Math.Max(1, rule.Interval);
        string Every(string unit) => interval == 1 ? $"Setiap {unit}" : $"Setiap {interval} {unit}";
        var dayNames = Indonesian.DateTimeFormat;
        var weekMask = rule.DaysOfWeek == 0 ? Bit(start.DayOfWeek) : rule.DaysOfWeek;

        var pattern = rule.Frequency switch
        {
            RecurrenceFrequency.Daily => Every("hari"),
            RecurrenceFrequency.Weekly =>
                $"{Every("minggu")} pada hari " + string.Join(", ", Enumerable.Range(1, 7)
                    .Select(i => (DayOfWeek)(i % 7))
                    .Where(day => (weekMask & Bit(day)) != 0)
                    .Select(day => dayNames.GetDayName(day))),
            RecurrenceFrequency.Monthly when rule.WeekOfMonth is { } nth && rule.Weekday is { } weekday =>
                $"{Every("bulan")} pada {dayNames.GetDayName(weekday)} {Ordinals[Math.Clamp(nth, 1, 5) - 1]}",
            RecurrenceFrequency.Monthly => $"{Every("bulan")} pada tanggal {rule.DayOfMonth ?? start.Day}",
            _ => $"{Every("tahun")} pada {start.ToString("d MMMM", Indonesian)}"
        };

        var ending = rule.End switch
        {
            RecurrenceEnd.Count => $"sebanyak {rule.Count} kejadian",
            RecurrenceEnd.Date when rule.EndDate is { } end => $"sampai {end.ToString("d MMM yyyy", Indonesian)}",
            _ => "tanpa tanggal akhir"
        };

        return includeStart
            ? $"{pattern}, mulai {start.ToString("d MMM yyyy", Indonesian)}, {ending}."
            : $"{pattern}, {ending}.";
    }
}
