using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class HardwareAvailabilityViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ILogger<HardwareAvailabilityViewModel> logger)
    : AvailabilityViewModel(dbContextFactory, configuration, logger, "Hardware Availability")
{
    protected override string TableName => "kpi_hardware_availability";

    protected override Task<List<AvailabilityValueRow>> QueryRowsAsync(AppDbContext db) =>
        db.HardwareAvailabilityRecords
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
