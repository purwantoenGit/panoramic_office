namespace PanoramicAdmin.Models;

/// <summary>Status Project Issue dihitung dari status seluruh Action Plan.</summary>
public static class ProjectIssueStatusRule
{
    public static string GetKind(string status) =>
        status.Trim().ToUpperInvariant() switch
        {
            "OPEN" => "open",
            "PROGRESS" or "IN PROGRESS" or "IN-PROGRESS" or "ONGOING" or "ON GOING" or "SEDANG BERJALAN" => "progress",
            "HOLD" or "ON HOLD" or "BLOCKED" or "PENDING" or "TERTUNDA" => "hold",
            "DONE" or "COMPLETED" or "CLOSED" or "SELESAI" => "done",
            _ => "other"
        };

    /// <summary>
    /// Mengembalikan null bila status tidak bisa ditentukan (belum ada Action Plan, ada status yang
    /// tidak dikenali, atau nama statusnya tidak aktif di Master Issue).
    /// </summary>
    public static string? Derive(
        IReadOnlyCollection<string> planStatuses,
        IReadOnlyCollection<string> activeStatuses)
    {
        var kinds = planStatuses.Select(GetKind).ToList();
        if (kinds.Count == 0 || kinds.Contains("other"))
        {
            return null;
        }

        string target;
        if (kinds.All(kind => kind == "done")) target = "done";
        else if (kinds.All(kind => kind == "open")) target = "open";
        else if (kinds.Contains("progress")) target = "progress";
        else if (kinds.Where(kind => kind != "done").All(kind => kind == "hold")) target = "hold";
        else if (kinds.Contains("done")) target = "progress"; // sebagian sudah selesai
        else target = "open"; // campuran Open dan Hold

        return planStatuses.Concat(activeStatuses).FirstOrDefault(status => GetKind(status) == target);
    }
}
