namespace PanoramicAdmin.Models;

/// <summary>Rencana implementasi project di satu site pada satu quarter (tabel dbo.pano_big_bang_plan).</summary>
public sealed class BigBangPlan
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int Year { get; set; }
    /// <summary>1 sampai 4.</summary>
    public int Quarter { get; set; }
    public string SiteName { get; set; } = string.Empty;
    public bool IsFinished { get; set; }
    public DateTime? FinishedDate { get; set; }

    /// <summary>Overdue = belum selesai dan akhir quarter sudah lewat.</summary>
    public bool IsOverdue(DateTime today) => !IsFinished && QuarterEnd(Year, Quarter) < today.Date;

    public static DateTime QuarterEnd(int year, int quarter) => new DateTime(year, quarter * 3, 1).AddMonths(1).AddDays(-1);
}

/// <summary>
/// Site existing: site yang sudah ada sebelum rencana Big Bang tahun berjalan (tabel dbo.pano_big_bang_existing).
/// Status "Done", "Progress", atau "Overdue" per site.
/// </summary>
public sealed class BigBangExisting
{
    public const string Done = "Done";
    public const string Progress = "Progress";
    public const string Overdue = "Overdue";

    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public string SiteName { get; set; } = string.Empty;
    public string Status { get; set; } = Done;

    public static bool IsValidStatus(string? status) => status is Done or Progress or Overdue;
}

/// <summary>Satu baris project di halaman Big Bang Project. <c>Sites</c> = site yang sudah punya rencana di tahun tersebut.</summary>
public sealed record BigBangRow(int ProjectId, string Name, string LogoIcon, string Stream, string Category,
    IReadOnlyList<string> Sites, IReadOnlyList<BigBangPlan> Plans, IReadOnlyList<BigBangExisting> Existing);

public sealed record BigBangPlanInput(IReadOnlyList<string> Sites, bool Finished);

/// <summary>Status site existing per nama site; site yang tidak ada di dictionary berarti tidak ditandai.</summary>
public sealed record BigBangExistingInput(IReadOnlyDictionary<string, string> Statuses);

public enum BigBangChipAction { Finish, Reopen, Move, Delete }

public sealed record BigBangChipResult(BigBangChipAction Action, int Quarter);

public static class BigBangQuarters
{
    public static string Months(int quarter) => quarter switch
    {
        1 => "Jan–Mar",
        2 => "Apr–Jun",
        3 => "Jul–Sep",
        _ => "Okt–Des"
    };

    public static string Label(int quarter) => $"Q{quarter} · {Months(quarter)}";
}
