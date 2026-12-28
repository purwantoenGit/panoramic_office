using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Agenda > Plan to Site (lihat Database/Scripts/Create_PlanToSite.sql).</summary>
public sealed class PlanToSiteStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<PlanToSiteRow>> ListAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.PlanToSites.AsNoTracking()
            .OrderByDescending(item => item.StartDate).ThenBy(item => item.Pic!.Nama).ThenBy(item => item.Id)
            .Select(item => new PlanToSiteRow(item.Id, item.PicId, item.Pic!.Nama, item.Pic.Role, item.ProjectId,
                item.Project!.Name, item.SiteName, item.StartDate, item.EndDate, item.Note))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<MasterPic>> ListPicsAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.MasterPics.AsNoTracking().OrderBy(pic => pic.Nama).ToListAsync();
    }

    /// <summary>Site yang direncanakan di Big Bang Project tahun ini; menjadi pilihan tujuan dinas.</summary>
    public async Task<IReadOnlyList<PlanSiteOption>> ListSiteOptionsAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var plans = await db.BigBangPlans.AsNoTracking()
            .Where(plan => plan.Year == BigBangStore.PlanYear)
            .Select(plan => new { plan.ProjectId, ProjectName = plan.Project!.Name, plan.SiteName, plan.Quarter, plan.Status })
            .ToListAsync();
        return plans
            .GroupBy(plan => (plan.ProjectId, plan.SiteName), new SiteKeyComparer())
            .Select(group => group.OrderBy(plan => plan.Quarter).First())
            .OrderBy(plan => plan.ProjectName).ThenBy(plan => plan.Quarter).ThenBy(plan => plan.SiteName)
            .Select(plan => new PlanSiteOption(plan.ProjectId, plan.ProjectName, plan.SiteName, plan.Quarter, plan.Status))
            .ToList();
    }

    /// <summary>Site existing Big Bang Project beserta statusnya (Done, Progress, Overdue, Plan).</summary>
    public async Task<IReadOnlyList<ExistingSiteInfo>> ListExistingAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var rows = await db.BigBangExistings.AsNoTracking()
            .Select(item => new ExistingSiteInfo(item.ProjectId, item.SiteName, item.Status))
            .ToListAsync();
        return rows
            .GroupBy(item => (item.ProjectId, item.SiteName), new SiteKeyComparer())
            .Select(group => group.First())
            .OrderBy(item => item.SiteName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Menambahkan satu penugasan per PIC yang dipilih.</summary>
    public async Task SaveAsync(PlanToSiteInput input)
    {
        var site = input.SiteName.Trim();
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        await using var db = await dbContextFactory.CreateDbContextAsync();

        foreach (var picId in input.PicIds.Distinct())
        {
            db.PlanToSites.Add(new PlanToSite
            {
                PicId = picId, ProjectId = input.ProjectId, SiteName = site,
                StartDate = input.StartDate.Date, EndDate = input.EndDate.Date, Note = note
            });
        }

        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<PlanToSiteRow>> ListForSiteAsync(int projectId, string siteName)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.PlanToSites.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.SiteName == siteName)
            .OrderBy(item => item.Pic!.Nama).ThenBy(item => item.Id)
            .Select(item => new PlanToSiteRow(item.Id, item.PicId, item.Pic!.Nama, item.Pic.Role, item.ProjectId,
                item.Project!.Name, item.SiteName, item.StartDate, item.EndDate, item.Note))
            .ToListAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.PlanToSites.Where(item => item.Id == id).ExecuteDeleteAsync();
    }

    private sealed class SiteKeyComparer : IEqualityComparer<(int ProjectId, string SiteName)>
    {
        public bool Equals((int ProjectId, string SiteName) x, (int ProjectId, string SiteName) y) =>
            x.ProjectId == y.ProjectId && string.Equals(x.SiteName, y.SiteName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((int ProjectId, string SiteName) value) =>
            HashCode.Combine(value.ProjectId, value.SiteName.ToUpperInvariant());
    }
}
