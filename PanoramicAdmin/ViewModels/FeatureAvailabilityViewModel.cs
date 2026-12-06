using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class FeatureAvailabilityViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ILogger<FeatureAvailabilityViewModel> logger)
    : AvailabilityViewModel(dbContextFactory, configuration, logger, "Feature Availability")
{
    protected override string TableName => "kpi_feature_availability";

    protected override Task<List<AvailabilityValueRow>> QueryRowsAsync(AppDbContext db) =>
        db.FeatureAvailabilityRecords
            .AsNoTracking()
            .GroupBy(record => new { record.Project, record.Item, record.Period, record.Site })
            .Select(group => new AvailabilityValueRow(
                group.Key.Project,
                group.Key.Item,
                group.Key.Period,
                group.Key.Site,
                group.Average(record => record.Actual),
                group.Count(),
                group.Count(record => record.Actual.HasValue),
                group.Max(record => record.UpdatedAt)))
            .ToListAsync();
}
