using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Big Bang Project (lihat Database/Scripts/Create_BigBangPlan.sql).</summary>
public sealed class BigBangStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    /// <summary>Big Bang Project hanya menampilkan project berkategori ini.</summary>
    public const string CategoryName = "Consumption";

    /// <summary>Tahun rencana Big Bang; site project di Master Project diambil dari rencana tahun ini.</summary>
    public const int PlanYear = 2027;

    /// <summary>Site aktif dari Master Sites: pilihan saat merencanakan site pada quarter.</summary>
    public async Task<IReadOnlyList<string>> ListActiveSitesAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.MasterSites.AsNoTracking()
            .Where(site => site.Status == "Active")
            .OrderBy(site => site.Sites)
            .Select(site => site.Sites)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<BigBangRow>> ListAsync(int year)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var projects = await db.Projects.AsNoTracking()
            .Where(p => p.CategoryProject == CategoryName)
            .OrderBy(p => p.Stream).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync();
        var plans = await db.BigBangPlans.AsNoTracking().Where(p => p.Year == year)
            .OrderBy(p => p.Quarter).ThenBy(p => p.SiteName)
            .ToListAsync();
        var existing = await db.BigBangExistings.AsNoTracking()
            .OrderBy(e => e.SiteName)
            .ToListAsync();

        var splits = await db.BigBangSplits.AsNoTracking().ToDictionaryAsync(s => s.ProjectId);

        BigBangRow Build(Project project, int part, string label) => new(
            project.Id, part, label, project.Name, project.LogoIcon, project.Stream, project.CategoryProject,
            plans.Where(plan => plan.ProjectId == project.Id && plan.Part == part)
                .Select(plan => plan.SiteName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            plans.Where(plan => plan.ProjectId == project.Id && plan.Part == part).ToList(),
            existing.Where(item => item.ProjectId == project.Id && item.Part == part).ToList());

        // Project yang dipecah tampil sebagai dua baris berurutan; yang lain tetap satu baris.
        return projects.SelectMany(project => splits.TryGetValue(project.Id, out var split)
            ? new[] { Build(project, 0, split.Name1), Build(project, 1, split.Name2) }
            : [Build(project, 0, string.Empty)]).ToList();
    }

    /// <summary>Memecah project jadi dua baris (atau mengganti nama kedua bagiannya bila sudah dipecah).</summary>
    public async Task SaveSplitAsync(int projectId, string name1, string name2)
    {
        var first = name1.Trim();
        var second = name2.Trim();
        if (first.Length == 0 || second.Length == 0) return;
        first = first.Length > 50 ? first[..50] : first;
        second = second.Length > 50 ? second[..50] : second;

        await using var db = await dbContextFactory.CreateDbContextAsync();
        var split = await db.BigBangSplits.FirstOrDefaultAsync(s => s.ProjectId == projectId);
        if (split is null)
        {
            db.BigBangSplits.Add(new BigBangSplit { ProjectId = projectId, Name1 = first, Name2 = second });
        }
        else
        {
            split.Name1 = first;
            split.Name2 = second;
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Menggabungkan kembali jadi satu baris. Data baris kedua dipindahkan ke baris pertama; site yang sudah ada di baris
    /// pertama dipertahankan dan duplikatnya dari baris kedua dibuang.
    /// </summary>
    public async Task MergeAsync(int projectId)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var plans = await db.BigBangPlans.Where(p => p.ProjectId == projectId).ToListAsync();
        var keptPlanSites = plans.Where(p => p.Part == 0).Select(p => p.SiteName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var plan in plans.Where(p => p.Part == 1))
        {
            if (keptPlanSites.Add(plan.SiteName)) plan.Part = 0;
            else db.BigBangPlans.Remove(plan);
        }

        var existing = await db.BigBangExistings.Where(e => e.ProjectId == projectId).ToListAsync();
        var keptExisting = existing.Where(e => e.Part == 0).Select(e => e.SiteName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in existing.Where(e => e.Part == 1))
        {
            if (keptExisting.Add(item.SiteName)) item.Part = 0;
            else db.BigBangExistings.Remove(item);
        }

        await db.BigBangSplits.Where(s => s.ProjectId == projectId).ExecuteDeleteAsync();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>Mengubah status satu site existing; status null berarti tanda dihapus.</summary>
    public async Task SetExistingAsync(int projectId, int part, string site, string? status)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var item = await db.BigBangExistings.FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Part == part && e.SiteName == site);
        if (status is null)
        {
            if (item is not null) db.BigBangExistings.Remove(item);
        }
        else if (BigBangExisting.IsValidStatus(status))
        {
            if (item is null) db.BigBangExistings.Add(new BigBangExisting { ProjectId = projectId, Part = part, SiteName = site, Status = status });
            else item.Status = status;
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Mengganti seluruh status site existing satu baris project dengan pilihan terbaru.</summary>
    public async Task SaveExistingAsync(int projectId, int part, IReadOnlyDictionary<string, string> statuses)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var current = await db.BigBangExistings.Where(e => e.ProjectId == projectId && e.Part == part).ToListAsync();

        db.BigBangExistings.RemoveRange(current.Where(e => !statuses.ContainsKey(e.SiteName)));
        foreach (var (site, status) in statuses)
        {
            if (!BigBangExisting.IsValidStatus(status)) continue;
            var item = current.FirstOrDefault(e => string.Equals(e.SiteName, site, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                db.BigBangExistings.Add(new BigBangExisting { ProjectId = projectId, Part = part, SiteName = site, Status = status });
            }
            else
            {
                item.Status = status;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Mendaftarkan site pada quarter. Site yang sudah punya rencana di tahun itu dipindahkan ke quarter ini.
    /// </summary>
    public async Task AddAsync(int projectId, int part, int year, int quarter, IEnumerable<string> sites, bool finished)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var names = sites.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var existing = await db.BigBangPlans
            .Where(p => p.ProjectId == projectId && p.Part == part && p.Year == year && names.Contains(p.SiteName))
            .ToListAsync();

        foreach (var name in names)
        {
            var plan = existing.FirstOrDefault(p => string.Equals(p.SiteName, name, StringComparison.OrdinalIgnoreCase));
            if (plan is null)
            {
                plan = new BigBangPlan { ProjectId = projectId, Part = part, Year = year, SiteName = name };
                db.BigBangPlans.Add(plan);
            }

            plan.Quarter = quarter;
            Apply(plan, finished);
        }

        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(int id, int quarter, bool finished)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var plan = await db.BigBangPlans.FindAsync(id);
        if (plan is null) return;
        plan.Quarter = quarter;
        Apply(plan, finished);
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.BigBangPlans.Where(p => p.Id == id).ExecuteDeleteAsync();
    }

    /// <summary>Mengubah status satu site pada quarter: Plan, Progress, Done, atau Overdue.</summary>
    public async Task SetStatusAsync(int id, string status)
    {
        if (!PlanStatus.IsValid(status)) return;
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var plan = await db.BigBangPlans.FindAsync(id);
        if (plan is null) return;
        Apply(plan, status == PlanStatus.Done);
        plan.Status = status;
        await db.SaveChangesAsync();
    }

    /// <summary>Menyimpan keterangan singkat site pada quarter; teks kosong menghapusnya.</summary>
    public async Task SetNoteAsync(int id, string? note)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var plan = await db.BigBangPlans.FindAsync(id);
        if (plan is null) return;
        var text = note?.Trim();
        plan.Note = string.IsNullOrEmpty(text) ? null : text.Length > 200 ? text[..200] : text;
        await db.SaveChangesAsync();
    }

    private static void Apply(BigBangPlan plan, bool finished)
    {
        if (finished && !plan.IsFinished) plan.FinishedDate = DateTime.Today;
        if (!finished) plan.FinishedDate = null;
        plan.IsFinished = finished;
        if (finished) plan.Status = PlanStatus.Done;
        else if (plan.Status == PlanStatus.Done) plan.Status = PlanStatus.Plan;
    }
}
