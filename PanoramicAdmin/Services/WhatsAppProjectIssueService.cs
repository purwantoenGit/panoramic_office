using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

public sealed class WhatsAppProjectIssueService(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<WhatsAppProjectIssueItem>> GetMoMAsync(
        string projectOrStatus,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var filter = projectOrStatus.Trim().ToUpperInvariant();
        var startDate = date.ToDateTime(TimeOnly.MinValue);
        var endDate = startDate.AddDays(1);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var issues = await db.ProjectIssues.AsNoTracking()
            .Where(issue =>
                issue.Tanggal >= startDate &&
                issue.Tanggal < endDate &&
                ((issue.Project != null && issue.Project.Name.ToUpper().Contains(filter)) ||
                 issue.StatusProject.ToUpper().Contains(filter)))
            .Include(issue => issue.Project)
            .Include(issue => issue.StrategicAction)
            .Include(issue => issue.ActionPlans)
                .ThenInclude(plan => plan.IssuerPic)
            .Include(issue => issue.ActionPlans)
                .ThenInclude(plan => plan.Pic)
            .Include(issue => issue.ActionPlans)
                .ThenInclude(plan => plan.PicAssignments)
                    .ThenInclude(assignment => assignment.Pic)
            .OrderBy(issue => issue.Id)
            .ToListAsync(cancellationToken);

        return issues.Select(issue => new WhatsAppProjectIssueItem(
            issue.Project?.Name ?? "(Project tidak tersedia)",
            issue.StatusProject,
            issue.Tanggal,
            issue.StrategicAction?.NamaStrategicAction ?? "(Strategic Action tidak tersedia)",
            issue.DueDate,
            issue.ActionPlans.Select(plan => new WhatsAppProjectActionPlanItem(
                plan.ActionPlan,
                plan.Status,
                plan.IssuerPic?.Nama ?? "(PIC tidak tersedia)",
                (plan.PicAssignments.Count > 0
                    ? plan.PicAssignments.Select(assignment => assignment.Pic?.Nama)
                    : plan.Pic is null ? [] : [plan.Pic.Nama])
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(name => name!)
                    .ToArray(),
                plan.Feedback)).ToArray()))
            .ToArray();
    }
}

public sealed record WhatsAppProjectIssueItem(
    string Project,
    string StatusProject,
    DateTime Tanggal,
    string StrategicAction,
    DateTime? DueDate,
    IReadOnlyList<WhatsAppProjectActionPlanItem> ActionPlans);

public sealed record WhatsAppProjectActionPlanItem(
    string ActionPlan,
    string Status,
    string Issuer,
    IReadOnlyList<string> Pics,
    string? Feedback);
