namespace PanoramicAdmin.Models;

public sealed record PlanToSiteConflict(string PicName, string ProjectName, string SiteName, DateTime StartDate, DateTime EndDate)
{
    public override string ToString() =>
        $"{PicName} sudah ditugaskan di site {SiteName}, project {ProjectName}, pada {FormatRange()}.";

    private string FormatRange()
    {
        if (StartDate.Date == EndDate.Date)
            return StartDate.ToString("dd MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));

        var culture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
        return $"{StartDate.ToString("dd MMMM yyyy", culture)} sampai {EndDate.ToString("dd MMMM yyyy", culture)}";
    }
}

public sealed class PlanToSiteConflictException(IReadOnlyList<PlanToSiteConflict> conflicts)
    : Exception(string.Join(" ", conflicts.Select(conflict => conflict.ToString())))
{
    public IReadOnlyList<PlanToSiteConflict> Conflicts { get; } = conflicts;
}

/// <summary>Penugasan satu PIC (Master PIC) untuk dinas ke site pada rentang tanggal (tabel dbo.pano_plan_to_site).</summary>
public sealed class PlanToSite
{
    public int Id { get; set; }
    public int PicId { get; set; }
    public MasterPic? Pic { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public string SiteName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Note { get; set; }
}

/// <summary>Site rencana dari Big Bang Project yang bisa dipilih sebagai tujuan dinas.</summary>
public sealed record PlanSiteOption(int ProjectId, string ProjectName, string SiteName, int Quarter, string Status, bool IsCustom = false);

/// <summary>Site existing dari Big Bang Project (sudah ada sebelum rencana tahun berjalan); hanya informasi.</summary>
public sealed record ExistingSiteInfo(int ProjectId, string ProjectName, string SiteName, string Status);

public sealed record PlanToSiteRow(int Id, int PicId, string PicName, string PicRole, int ProjectId, string ProjectName,
    string SiteName, DateTime StartDate, DateTime EndDate, string? Note)
{
    /// <summary>Akan datang, Berlangsung, atau Selesai terhadap tanggal <paramref name="today"/>.</summary>
    public string StatusOn(DateTime today) =>
        EndDate.Date < today.Date ? PlanToSiteStatus.Done
        : StartDate.Date > today.Date ? PlanToSiteStatus.Upcoming
        : PlanToSiteStatus.Ongoing;
}

public static class PlanToSiteStatus
{
    public const string Upcoming = "Akan datang";
    public const string Ongoing = "Berlangsung";
    public const string Done = "Selesai";
}

/// <summary>Isian dialog; saat tambah satu baris dibuat untuk tiap PIC yang dipilih.</summary>
public sealed record PlanToSiteInput(IReadOnlyList<int> PicIds, int ProjectId, string SiteName,
    DateTime StartDate, DateTime EndDate, string? Note);
