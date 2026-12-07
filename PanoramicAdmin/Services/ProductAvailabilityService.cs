using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.ViewModels;

namespace PanoramicAdmin.Services;

/// <summary>Nilai YTD Feature dan Hardware Availability satu produk; null berarti belum ada data.</summary>
public sealed record ProductAvailability(double? Feature, double? Hardware);

/// <summary>
/// Menghitung YTD Feature dan Hardware Availability per produk untuk Main Dashboard.
/// Rumus sama dengan <see cref="AvailabilityViewModel"/>: nilai bulanan per project dibobot jumlah
/// record ber-actual, YTD adalah rata-rata bulanan Januari sampai periode terakhir tahun berjalan.
/// </summary>
public sealed class ProductAvailabilityService(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ILogger<ProductAvailabilityService> logger)
{
    /// <summary>Kunci hasil adalah nama project yang sudah dinormalkan; gunakan <see cref="Normalize"/>.</summary>
    public async Task<IReadOnlyDictionary<string, ProductAvailability>> GetYtdAsync(int year)
    {
        var empty = new Dictionary<string, ProductAvailability>();
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("PanoramicDb")))
        {
            return empty;
        }

        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var masterProjects = await db.Projects.AsNoTracking().Include(p => p.Sites).ToListAsync();
            var masterSites = masterProjects
                .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.SelectMany(p => p.Sites).Select(s => s.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase);

            var prefix = year.ToString(CultureInfo.InvariantCulture);
            var feature = await db.FeatureAvailabilityRecords.AsNoTracking()
                .Where(r => r.Actual != null && r.Period.StartsWith(prefix))
                .GroupBy(r => new { r.Project, r.Period, r.Site })
                .Select(g => new Row(g.Key.Project, g.Key.Period, g.Key.Site, g.Average(r => r.Actual), g.Count()))
                .ToListAsync();
            var hardware = await db.HardwareAvailabilityRecords.AsNoTracking()
                .Where(r => r.Actual != null && r.Period.StartsWith(prefix))
                .GroupBy(r => new { r.Project, r.Period, r.Site })
                .Select(g => new Row(g.Key.Project, g.Key.Period, g.Key.Site, g.Average(r => r.Actual), g.Count()))
                .ToListAsync();

            var featureYtd = Ytd(feature, masterSites);
            var hardwareYtd = Ytd(hardware, masterSites);
            return featureYtd.Keys.Union(hardwareYtd.Keys).ToDictionary(
                key => key,
                key => new ProductAvailability(
                    featureYtd.GetValueOrDefault(key), hardwareYtd.GetValueOrDefault(key)));
        }
        catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException
                                              or InvalidOperationException or ArgumentException)
        {
            logger.LogError(exception, "Unable to load product availability for the Main Dashboard.");
            return empty;
        }
    }

    /// <summary>Huruf kecil tanpa spasi dan tanda baca, agar "MH-02" cocok dengan "MH 02".</summary>
    public static string Normalize(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static Dictionary<string, double> Ytd(
        IEnumerable<Row> rows, Dictionary<string, HashSet<string>> masterSites) =>
        rows.Where(r => masterSites.TryGetValue(r.Project.Trim(), out var sites) && sites.Contains(r.Site.Trim()))
            .GroupBy(r => (Key: Normalize(r.Project), r.Period))
            .Select(g => (g.Key.Key, g.Key.Period,
                Value: g.Sum(r => r.Actual!.Value * r.Count) / g.Sum(r => r.Count)))
            .GroupBy(m => m.Key)
            .ToDictionary(g => g.Key, g => g.Average(m => m.Value));

    private sealed record Row(string Project, string Period, string Site, double? Actual, int Count);
}
