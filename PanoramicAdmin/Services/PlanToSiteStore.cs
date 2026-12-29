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
            .Select(item => new PlanToSiteRow(item.Id, item.PicId, (string.IsNullOrWhiteSpace(item.Pic!.Nickname) ? item.Pic.Nama : item.Pic.Nickname), item.Pic.Role, item.ProjectId,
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
            .DistinctBy(plan => (plan.ProjectId, plan.SiteName, plan.Quarter))
            .OrderBy(plan => plan.ProjectName).ThenBy(plan => plan.Quarter).ThenBy(plan => plan.SiteName)
            .Select(plan => new PlanSiteOption(plan.ProjectId, plan.ProjectName, plan.SiteName, plan.Quarter, plan.Status))
            .ToList();
    }

    /// <summary>Site existing Big Bang Project beserta statusnya (Done, Progress, Overdue, Plan).</summary>
    public async Task<IReadOnlyList<ExistingSiteInfo>> ListExistingAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var rows = await db.BigBangExistings.AsNoTracking()
            .Where(item => item.Project != null && !string.IsNullOrWhiteSpace(item.SiteName))
            .Select(item => new ExistingSiteInfo(item.ProjectId, item.Project!.Name, item.SiteName, item.Status))
            .ToListAsync();
        return rows
            .GroupBy(item => (item.ProjectId, item.SiteName), new SiteKeyComparer())
            .Select(group => group.First())
            .OrderBy(item => item.ProjectName).ThenBy(item => item.SiteName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Menambahkan satu penugasan per PIC yang dipilih.</summary>
    public async Task SaveAsync(PlanToSiteInput input)
    {
        var site = input.SiteName.Trim();
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        var picIds = input.PicIds.Distinct().ToList();
        await using var db = await dbContextFactory.CreateDbContextAsync();

        await ThrowIfConflictAsync(db, picIds, input.StartDate, input.EndDate);

        foreach (var picId in picIds)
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
            .Select(item => new PlanToSiteRow(item.Id, item.PicId, (string.IsNullOrWhiteSpace(item.Pic!.Nickname) ? item.Pic.Nama : item.Pic.Nickname), item.Pic.Role, item.ProjectId,
                item.Project!.Name, item.SiteName, item.StartDate, item.EndDate, item.Note))
            .ToListAsync();
    }

    /// <summary>Mengubah tanggal dan keterangan satu penugasan.</summary>
    public async Task UpdateAsync(int id, DateTime startDate, DateTime endDate, string? note)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var item = await db.PlanToSites.FindAsync(id);
        if (item is null) return;
        await ThrowIfConflictAsync(db, [item.PicId], startDate, endDate, [id]);
        item.StartDate = startDate.Date;
        item.EndDate = endDate.Date;
        item.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await db.SaveChangesAsync();
    }

    public async Task UpdateAssignmentsAsync(IReadOnlyCollection<int> ids, DateTime startDate, DateTime endDate, string? note)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var items = await db.PlanToSites
            .Where(item => ids.Contains(item.Id))
            .ToListAsync();
        await ThrowIfConflictAsync(db, items.Select(item => item.PicId).Distinct().ToList(), startDate, endDate, ids);

        foreach (var item in items)
        {
            item.StartDate = startDate.Date;
            item.EndDate = endDate.Date;
            if (!string.IsNullOrWhiteSpace(note))
                item.Note = note.Trim();
        }

        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.PlanToSites.Where(item => item.Id == id).ExecuteDeleteAsync();
    }

    private static async Task ThrowIfConflictAsync(
        AppDbContext db, IReadOnlyCollection<int> picIds, DateTime startDate, DateTime endDate,
        IReadOnlyCollection<int>? excludedIds = null)
    {
        if (picIds.Count == 0) return;

        var start = startDate.Date;
        var end = endDate.Date;
        var excluded = excludedIds ?? [];
        var conflicts = await db.PlanToSites.AsNoTracking()
            .Where(item => picIds.Contains(item.PicId) &&
                           !excluded.Contains(item.Id) &&
                           item.StartDate.Date <= end &&
                           item.EndDate.Date >= start)
            .OrderBy(item => item.StartDate)
            .Select(item => new PlanToSiteConflict(
                (string.IsNullOrWhiteSpace(item.Pic!.Nickname) ? item.Pic.Nama : item.Pic.Nickname),
                item.Project!.Name,
                item.SiteName,
                item.StartDate,
                item.EndDate))
            .ToListAsync();

        if (conflicts.Count > 0)
            throw new PlanToSiteConflictException(conflicts);
    }

    private sealed class SiteKeyComparer : IEqualityComparer<(int ProjectId, string SiteName)>
    {
        public bool Equals((int ProjectId, string SiteName) x, (int ProjectId, string SiteName) y) =>
            x.ProjectId == y.ProjectId && string.Equals(x.SiteName, y.SiteName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((int ProjectId, string SiteName) value) =>
            HashCode.Combine(value.ProjectId, value.SiteName.ToUpperInvariant());
    }
}
