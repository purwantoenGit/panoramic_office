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
    /// <summary>Bagian project: 0 = baris pertama (atau project yang tidak dipecah), 1 = baris kedua.</summary>
    public int Part { get; set; }
    public string SiteName { get; set; } = string.Empty;
    public bool IsFinished { get; set; }
    public DateTime? FinishedDate { get; set; }
    /// <summary>Status yang dipilih: Plan, Progress, Done, atau Overdue. <c>IsFinished</c> selalu sama dengan Status == Done.</summary>
    public string Status { get; set; } = PlanStatus.Plan;
    /// <summary>Keterangan singkat, mis. produk yang akan dipakai di site ini ("Smart-D Display").</summary>
    public string? Note { get; set; }

    /// <summary>Status yang ditampilkan: site berstatus Plan yang quarter-nya sudah lewat otomatis dianggap Overdue.</summary>
    public string EffectiveStatus(DateTime today) =>
        IsFinished ? PlanStatus.Done
        : Status == PlanStatus.Plan && QuarterEnd(Year, Quarter) < today.Date ? PlanStatus.Overdue
        : PlanStatus.IsValid(Status) ? Status : PlanStatus.Plan;

    public bool IsOverdue(DateTime today) => EffectiveStatus(today) == PlanStatus.Overdue;

    public static DateTime QuarterEnd(int year, int quarter) => new DateTime(year, quarter * 3, 1).AddMonths(1).AddDays(-1);
}

public static class PlanStatus
{
    public const string Plan = "Plan";
    public const string Progress = "Progress";
    public const string Done = "Done";
    public const string Overdue = "Overdue";

    public static bool IsValid(string? status) => status is Plan or Progress or Done or Overdue;
}

/// <summary>
/// Site existing: site yang sudah ada sebelum rencana Big Bang tahun berjalan (tabel dbo.pano_big_bang_existing).
/// Status "Done", "Progress", atau "Overdue" per site.
/// </summary>
public sealed class BigBangExisting
{
    public const string Plan = "Plan";
    public const string Done = "Done";
    public const string Progress = "Progress";
    public const string Overdue = "Overdue";

    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    /// <summary>Bagian project: 0 = baris pertama (atau project yang tidak dipecah), 1 = baris kedua.</summary>
    public int Part { get; set; }
    public string SiteName { get; set; } = string.Empty;
    public string Status { get; set; } = Done;

    public static bool IsValidStatus(string? status) => status is Plan or Done or Progress or Overdue;
}

/// <summary>Project yang dipecah jadi 2 baris di Big Bang Project (tabel dbo.pano_big_bang_split); hanya berisi nama kedua bagian.</summary>
public sealed class BigBangSplit
{
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public string Name1 { get; set; } = string.Empty;
    public string Name2 { get; set; } = string.Empty;
}

/// <summary>
/// Satu baris di halaman Big Bang Project. Project biasa satu baris (<c>Part</c> 0, <c>Label</c> kosong); project yang dipecah
/// menghasilkan dua baris (<c>Part</c> 0 dan 1) dengan <c>Label</c> nama bagiannya. <c>Sites</c> = site yang sudah punya rencana di tahun tersebut.
/// </summary>
public sealed record BigBangRow(int ProjectId, int Part, string Label, string Name, string LogoIcon, string Stream, string Category,
    IReadOnlyList<string> Sites, IReadOnlyList<BigBangPlan> Plans, IReadOnlyList<BigBangExisting> Existing)
{
    public bool IsSplit => Label.Length > 0;
}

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
