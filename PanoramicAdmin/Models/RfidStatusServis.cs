using System.Globalization;
using System.Text.RegularExpressions;

namespace PanoramicAdmin.Models;

/// <summary>Satu baris data dari workflow n8n "WA - Status Servis" (nilai tanggal-jam apa adanya dari SQL Server).</summary>
public sealed class RfidStatusServisRow
{
    public string? EquipNo { get; set; }
    public string? PlanStartDate { get; set; }
    public string? PlanStartTime { get; set; }
    public string? EstimadeRfu { get; set; }
    public string? UpdateEstimatedRfu1 { get; set; }
    public string? UpdateEstimatedRfu2 { get; set; }
    public string? UpdateEstimatedRfu3 { get; set; }
    public string? WashingAt { get; set; }
    public string? TyreAt { get; set; }
    public string? WsInAt { get; set; }
    public string? WsBay { get; set; }
    public string? RfuInAt { get; set; }
    public string? RfuOutAt { get; set; }
    public string? LastLocation { get; set; }
    public string? LastSeen { get; set; }
    public bool IsCarryover { get; set; }
}

/// <summary>Balasan webhook n8n: { district, date, units: [...] }.</summary>
public sealed class RfidStatusServisResponse
{
    public string? District { get; set; }
    public string? Date { get; set; }
    public List<RfidStatusServisRow>? Units { get; set; }
}

public enum RfidServisStatus
{
    Belum,
    Washing,
    Bay,
    Selesai
}

public sealed record RfidStatusServisUnit(
    string EquipNo,
    bool Carryover,
    string? Plan,
    string? Washing,
    bool NotWashed,
    string? Tyre,
    string? WsIn,
    string? WsBay,
    string? RfuEstimate,
    string? RfuEstimateWas,
    string? RfuIn,
    string? RfuOut,
    string? LastLocation,
    string? LastSeen,
    RfidServisStatus Status);

/// <summary>
/// Tampilan status servis berdasarkan RFID; sama dengan gambar yang dikirim bot WhatsApp
/// (<c>!servis smms today</c>). Unit hari ini lebih dulu, lalu unit plan kemarin yang belum selesai.
/// </summary>
public sealed class RfidStatusServisView
{
    private static readonly string[] EnglishMonths =
        ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private static readonly Regex ClockPattern = new(@"(?:^|[T ])(\d{2}):(\d{2})", RegexOptions.Compiled);
    private static readonly Regex DateClockPattern = new(@"^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})", RegexOptions.Compiled);
    private static readonly Regex DatePattern = new(@"^(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2}))?", RegexOptions.Compiled);
    private static readonly Regex StampPattern = new(@"^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}", RegexOptions.Compiled);

    public required string District { get; init; }
    public required DateOnly Date { get; init; }
    public required IReadOnlyList<RfidStatusServisUnit> Units { get; init; }
    public DateTimeOffset LoadedAt { get; init; } = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));

    public IEnumerable<RfidStatusServisUnit> TodayUnits => Units.Where(unit => !unit.Carryover);
    public IEnumerable<RfidStatusServisUnit> CarryoverUnits => Units.Where(unit => unit.Carryover);
    public int Count(RfidServisStatus status) => TodayUnits.Count(unit => unit.Status == status);
    public int NotWashedCount => TodayUnits.Count(unit => unit.NotWashed);

    public static RfidStatusServisView Build(string district, DateOnly date, RfidStatusServisResponse response)
    {
        var units = (response.Units ?? []).Select(BuildUnit).ToList();
        return new RfidStatusServisView
        {
            District = district,
            Date = date,
            Units = [.. units.Where(unit => !unit.Carryover), .. units.Where(unit => unit.Carryover)]
        };
    }

    private static RfidStatusServisUnit BuildUnit(RfidStatusServisRow row)
    {
        // Unit plan servis kemarin: setiap jam tahapan disertai tanggal ("14/12 21:00").
        var carryover = row.IsCarryover;
        Func<string?, string?> stageTime = carryover ? FormatDateClock : FormatClock;

        var washing = stageTime(row.WashingAt);
        var tyre = stageTime(row.TyreAt);
        var wsIn = stageTime(row.WsInAt);
        // RFU IN / RFU OUT yang terbaca sebelum WS IN (atau tanpa WS IN) dikosongkan.
        var rfuIn = OnOrAfter(row.RfuInAt, row.WsInAt) ? stageTime(row.RfuInAt) : null;
        var rfuOut = OnOrAfter(row.RfuOutAt, row.WsInAt) ? stageTime(row.RfuOutAt) : null;
        var reachedLaterStage = tyre is not null || wsIn is not null || rfuIn is not null || rfuOut is not null;
        var lastLocation = (row.LastLocation ?? string.Empty).Trim();

        var status = RfidServisStatus.Belum;
        if (rfuOut is not null) status = RfidServisStatus.Selesai;
        else if (wsIn is not null || rfuIn is not null) status = RfidServisStatus.Bay;
        else if (washing is not null || tyre is not null) status = RfidServisStatus.Washing;

        var planClock = FormatClock(row.PlanStartTime);
        var planDate = DatePattern.Match(row.PlanStartDate ?? string.Empty);
        var plan = carryover && planDate.Success && planClock is not null
            ? $"{planDate.Groups[3].Value}/{planDate.Groups[2].Value} {planClock}"
            : planClock;

        var initial = FormatRfu(row.EstimadeRfu);
        var latest = FormatRfu(row.UpdateEstimatedRfu3)
                     ?? FormatRfu(row.UpdateEstimatedRfu2)
                     ?? FormatRfu(row.UpdateEstimatedRfu1)
                     ?? initial;

        return new RfidStatusServisUnit(
            EquipNo: string.IsNullOrWhiteSpace(row.EquipNo) ? "-" : row.EquipNo,
            Carryover: carryover,
            Plan: plan,
            Washing: washing,
            // Terbaca di tahap berikutnya tanpa pernah terbaca di Washing berarti belum dicuci.
            NotWashed: washing is null && reachedLaterStage,
            Tyre: tyre,
            WsIn: wsIn,
            WsBay: FormatBay(row.WsBay),
            RfuEstimate: latest,
            RfuEstimateWas: latest is not null && initial is not null && initial != latest ? initial : null,
            RfuIn: rfuIn,
            RfuOut: rfuOut,
            LastLocation: lastLocation.Length > 0 ? FormatBay(lastLocation) : null,
            LastSeen: lastLocation.Length > 0 ? stageTime(row.LastSeen) : null,
            Status: status);
    }

    /// <summary>Hanya jam (HH:mm) dari nilai tanggal-jam.</summary>
    public static string? FormatClock(string? value)
    {
        var match = ClockPattern.Match((value ?? string.Empty).Trim());
        return match.Success ? $"{match.Groups[1].Value}:{match.Groups[2].Value}" : null;
    }

    /// <summary>Tanggal dan jam ("14/12 21:00"); null bila tidak ada jam.</summary>
    public static string? FormatDateClock(string? value)
    {
        var match = DateClockPattern.Match((value ?? string.Empty).Trim());
        return match.Success
            ? $"{match.Groups[3].Value}/{match.Groups[2].Value} {match.Groups[4].Value}:{match.Groups[5].Value}"
            : null;
    }

    /// <summary>Estimasi RFU, misalnya "2026-12-13T17:30:00" menjadi "13 Dec 17:30".</summary>
    public static string? FormatRfu(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return null;

        var match = DatePattern.Match(text);
        if (!match.Success) return text;

        var date = $"{int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)} " +
                   EnglishMonths[int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) - 1];
        var hasClock = match.Groups[4].Success && !(match.Groups[4].Value == "00" && match.Groups[5].Value == "00");
        return hasClock ? $"{date} {match.Groups[4].Value}:{match.Groups[5].Value}" : date;
    }

    /// <summary>"BAYS 8 DALAM" menjadi "Bays 8 Dalam"; nama lain (Washing, RFU OUT) dibiarkan.</summary>
    public static string? FormatBay(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return null;
        return Regex.IsMatch(text, @"^bays?\s", RegexOptions.IgnoreCase)
            ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant())
            : text;
    }

    private static bool OnOrAfter(string? value, string? reference)
    {
        var stamp = Stamp(value);
        var referenceStamp = Stamp(reference);
        return stamp is not null && referenceStamp is not null &&
               string.CompareOrdinal(stamp, referenceStamp) >= 0;
    }

    private static string? Stamp(string? value)
    {
        var match = StampPattern.Match((value ?? string.Empty).Trim());
        return match.Success ? match.Value.Replace(' ', 'T') : null;
    }
}
