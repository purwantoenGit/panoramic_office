using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

/// <summary>
/// Dasar halaman Feature dan Hardware Availability. Data dimuat sekali dari database;
/// pergantian filter dan mode dihitung di memori sehingga halaman tidak berkedip.
/// </summary>
public abstract class AvailabilityViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ILogger logger,
    string metricName)
{
    private const int TrendPeriodLimit = 12;

    private readonly MetricDefinition _metric =
        MetricDefinition.All.First(metric => metric.Name == metricName);

    private List<AvailabilityValueRow> _rows = [];

    public event Action? StateChanged;

    /// <summary>Nama tabel di database, untuk pesan galat.</summary>
    protected abstract string TableName { get; }

    /// <summary>
    /// Nilai per project, item, periode, dan site dari tabel sumber. Pengelompokan dijalankan
    /// langsung pada entitas tabel karena EF tidak dapat mengelompokkan hasil proyeksi.
    /// </summary>
    protected abstract Task<List<AvailabilityValueRow>> QueryRowsAsync(AppDbContext db);

    public string MetricName => metricName;
    public bool IsLoading { get; private set; } = true;
    public string? DatabaseError { get; private set; }
    public bool IsYtd { get; private set; }
    public string SelectedSite { get; private set; } = string.Empty;
    public string SelectedPeriod { get; private set; } = string.Empty;
    public string SelectedProject { get; private set; } = string.Empty;
    public string Search { get; private set; } = string.Empty;
    public bool OnlyBelow { get; private set; }

    public IReadOnlyList<AvailabilityOption> SiteOptions { get; private set; } = [];
    public IReadOnlyList<AvailabilityOption> ProjectOptions { get; private set; } = [];
    public IReadOnlyList<string> AvailablePeriods { get; private set; } = [];

    public double? Actual { get; private set; }
    public double? OtherModeActual { get; private set; }
    public double? Delta { get; private set; }
    public string? PreviousPeriod { get; private set; }
    public int ProjectCount { get; private set; }
    public int ProjectOnTargetCount { get; private set; }
    public int BelowValueCount { get; private set; }
    public int RecordCount { get; private set; }
    public int ActualCount { get; private set; }
    public DateTime? LastUpdatedAt { get; private set; }

    public IReadOnlyList<AvailabilityTrendPoint> Trend { get; private set; } = [];
    public IReadOnlyList<AvailabilityOption> Ranking { get; private set; } = [];
    public IReadOnlyList<string> TableSites { get; private set; } = [];
    public IReadOnlyList<AvailabilityTableGroup> TableGroups { get; private set; } = [];

    public double Target => _metric.GreenAbove;
    public double RedBelow => _metric.RedBelow;
    public string ModeLabel => IsYtd ? "YTD" : "MTD";
    public string OtherModeLabel => IsYtd ? "MTD" : "YTD";
    public string PeriodRangeLabel => GetRangeLabel(SelectedPeriod, IsYtd);
    public string OtherPeriodRangeLabel => GetRangeLabel(SelectedPeriod, !IsYtd);

    public MetricStatus StatusOf(double? value) => _metric.StatusOf(value);

    public string CssOf(double? value) => StatusOf(value) switch
    {
        MetricStatus.Good => "good",
        MetricStatus.Warning => "warn",
        MetricStatus.Bad => "bad",
        _ => "none"
    };

    public static string Format(double? value) =>
        value?.ToString("0.00", CultureInfo.InvariantCulture) ?? "–";

    public static bool TryParsePeriod(string period, out DateTime date) =>
        DateTime.TryParseExact(period, "yyyyMM", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date);

    public static string FormatPeriodLabel(string period) =>
        TryParsePeriod(period, out var date)
            ? date.ToString("MMM yyyy", CultureInfo.GetCultureInfo("id-ID"))
            : period;

    public async Task LoadAsync()
    {
        IsLoading = true;
        DatabaseError = null;
        NotifyStateChanged();

        try
        {
            if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("PanoramicDb")))
            {
                DatabaseError = "Konfigurasi koneksi database PanoramicDb belum tersedia.";
                logger.LogError("The PanoramicDb connection string is missing or empty.");
                return;
            }

            await using var db = await dbContextFactory.CreateDbContextAsync();
            var masterProjects = await db.Projects
                .AsNoTracking()
                .Include(project => project.Sites)
                .ToListAsync();
            var masterSites = masterProjects
                .GroupBy(project => project.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.SelectMany(project => project.Sites)
                        .Select(site => site.Name.Trim())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase);

            var rows = await QueryRowsAsync(db);

            // Hanya pasangan project dan site yang terdaftar di master data.
            _rows = rows
                .Where(row => masterSites.TryGetValue(row.Project.Trim(), out var sites) &&
                              sites.Contains(row.Site.Trim()))
                .ToList();
            Recalculate();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load {Metric} data.", metricName);
            DatabaseError = exception.Number == 208
                ? $"Tabel dbo.{TableName} belum tersedia di db_panoramic."
                : $"Database {metricName} tidak dapat dihubungi. Periksa koneksi SQL Server.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "{Metric} database configuration or mapping is invalid.", metricName);
            DatabaseError = $"Konfigurasi database {metricName} tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "{Metric} database connection configuration is invalid.", metricName);
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public void SelectSite(string site)
    {
        SelectedSite = site;
        SelectedProject = string.Empty;
        Refresh();
    }

    public void SelectPeriod(string period)
    {
        SelectedPeriod = period;
        Refresh();
    }

    public void SelectProject(string project)
    {
        SelectedProject = project;
        Refresh();
    }

    public void SetMode(bool isYtd)
    {
        IsYtd = isYtd;
        Refresh();
    }

    public void ResetFilters()
    {
        SelectedSite = string.Empty;
        SelectedPeriod = string.Empty;
        SelectedProject = string.Empty;
        Refresh();
    }

    public void SetSearch(string search)
    {
        Search = search;
        BuildTable();
        NotifyStateChanged();
    }

    public void ToggleOnlyBelow()
    {
        OnlyBelow = !OnlyBelow;
        BuildTable();
        NotifyStateChanged();
    }

    private void Refresh()
    {
        Recalculate();
        NotifyStateChanged();
    }

    private void Recalculate()
    {
        var actualRows = _rows.Where(row => row.Actual.HasValue).ToList();
        var sites = actualRows
            .Select(row => row.Site)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(site => site, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (!sites.Contains(SelectedSite, StringComparer.Ordinal))
        {
            SelectedSite = string.Empty;
        }

        var siteRows = actualRows.Where(MatchesSite).ToList();
        AvailablePeriods = siteRows
            .Select(row => row.Period)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(period => period, StringComparer.Ordinal)
            .ToList();
        if (!AvailablePeriods.Contains(SelectedPeriod, StringComparer.Ordinal))
        {
            SelectedPeriod = AvailablePeriods.FirstOrDefault() ?? string.Empty;
        }

        var projects = siteRows
            .Select(row => row.Project)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (!projects.Contains(SelectedProject, StringComparer.Ordinal))
        {
            SelectedProject = string.Empty;
        }

        var allProjectValues = ToMonthlyValues(siteRows);
        var selectedValues = string.IsNullOrEmpty(SelectedProject)
            ? allProjectValues
            : allProjectValues.Where(value => value.Project == SelectedProject).ToList();

        var valuesBySite = actualRows.ToLookup(row => row.Site, StringComparer.OrdinalIgnoreCase);
        SiteOptions = sites
            .Select(site => new AvailabilityOption(
                site, Average(ToMonthlyValues(valuesBySite[site]), SelectedPeriod, IsYtd)))
            .ToList();
        ProjectOptions = projects
            .Select(project => new AvailabilityOption(
                project,
                Average(allProjectValues.Where(value => value.Project == project), SelectedPeriod, IsYtd)))
            .ToList();
        Ranking = ProjectOptions
            .Where(option => option.Score.HasValue)
            .OrderByDescending(option => option.Score)
            .ToList();

        Actual = Average(selectedValues, SelectedPeriod, IsYtd);
        OtherModeActual = Average(selectedValues, SelectedPeriod, !IsYtd);
        PreviousPeriod = AvailablePeriods
            .FirstOrDefault(period => string.CompareOrdinal(period, SelectedPeriod) < 0);
        var previous = PreviousPeriod is null ? null : Average(selectedValues, PreviousPeriod, IsYtd);
        Delta = Actual - previous;

        var projectScores = Ranking
            .Where(option => string.IsNullOrEmpty(SelectedProject) || option.Name == SelectedProject)
            .ToList();
        ProjectCount = projectScores.Count;
        ProjectOnTargetCount = projectScores.Count(option => StatusOf(option.Score) == MetricStatus.Good);

        Trend = AvailablePeriods
            .Where(period => string.CompareOrdinal(period, SelectedPeriod) <= 0)
            .Take(TrendPeriodLimit)
            .Reverse()
            .Select(period => (Period: period, Value: Average(selectedValues, period, IsYtd)))
            .Where(point => point.Value.HasValue)
            .Select(point => new AvailabilityTrendPoint(
                point.Period, point.Value!.Value, CountItems(actualRows, point.Period)))
            .ToList();

        var currentRows = _rows
            .Where(row => row.Period == SelectedPeriod && MatchesSite(row) && MatchesProject(row))
            .ToList();
        RecordCount = currentRows.Sum(row => row.RecordCount);
        ActualCount = currentRows.Sum(row => row.ActualCount);
        LastUpdatedAt = currentRows.Select(row => row.LastUpdatedAt).Max();

        BuildTable();
    }

    private void BuildTable()
    {
        var rows = _rows
            .Where(row => row.Actual.HasValue && MatchesSite(row) && MatchesProject(row) &&
                          IsInRange(row.Period, SelectedPeriod, IsYtd))
            .ToList();
        TableSites = rows
            .Select(row => row.Site)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(site => site, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var items = rows
            .GroupBy(row => (row.Project, row.Item))
            .Select(group =>
            {
                // YTD: rata-rata nilai bulanan tiap site.
                var bySite = group
                    .GroupBy(row => row.Site, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(site => site.Key, site => site.Average(row => row.Actual!.Value),
                        StringComparer.OrdinalIgnoreCase);
                var cells = TableSites
                    .Select(site => bySite.TryGetValue(site, out var value) ? value : (double?)null)
                    .ToList();
                return (group.Key.Project, Row: new AvailabilityTableRow(
                    group.Key.Item, cells, bySite.Values.Average()));
            })
            .ToList();
        BelowValueCount = items.Sum(item => item.Row.Cells.Count(value => StatusOf(value) == MetricStatus.Bad));

        var search = Search.Trim();
        TableGroups = items
            .Where(item => search.Length == 0 ||
                           item.Project.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                           item.Row.Item.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Where(item => !OnlyBelow || item.Row.Cells.Any(value => StatusOf(value) == MetricStatus.Bad))
            .GroupBy(item => item.Project)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new AvailabilityTableGroup(
                group.Key,
                group.Select(item => item.Row)
                    .OrderBy(row => row.Item, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .ToList();
    }

    /// <summary>Jumlah item (per project) yang punya nilai pada periode itu, sesuai filter site dan project.</summary>
    private int CountItems(IEnumerable<AvailabilityValueRow> actualRows, string period) =>
        actualRows
            .Where(row => row.Period == period && MatchesSite(row) && MatchesProject(row))
            .Select(row => (row.Project, row.Item))
            .Distinct()
            .Count();

    private bool MatchesSite(AvailabilityValueRow row) =>
        string.IsNullOrEmpty(SelectedSite) ||
        string.Equals(row.Site, SelectedSite, StringComparison.OrdinalIgnoreCase);

    private bool MatchesProject(AvailabilityValueRow row) =>
        string.IsNullOrEmpty(SelectedProject) || row.Project == SelectedProject;

    private static bool IsInRange(string period, string through, bool isYtd) =>
        isYtd
            ? through.Length >= 4 &&
              period.StartsWith(through[..4], StringComparison.Ordinal) &&
              string.CompareOrdinal(period, through) <= 0
            : period == through;

    /// <summary>Nilai bulanan per project, dibobot jumlah record yang memiliki actual.</summary>
    private static List<MonthlyValue> ToMonthlyValues(IEnumerable<AvailabilityValueRow> rows) =>
        rows.GroupBy(row => (row.Period, row.Project))
            .Select(group => new MonthlyValue(
                group.Key.Period,
                group.Key.Project,
                group.Sum(row => row.Actual!.Value * row.ActualCount) / group.Sum(row => row.ActualCount)))
            .ToList();

    /// <summary>MTD: rata-rata antar project. YTD: rata-rata bulanan tiap project, lalu antar project.</summary>
    private static double? Average(IEnumerable<MonthlyValue> values, string through, bool isYtd)
    {
        var perProject = values
            .Where(value => IsInRange(value.Period, through, isYtd))
            .GroupBy(value => value.Project)
            .Select(group => group.Average(value => value.Value))
            .ToList();
        return perProject.Count == 0 ? null : perProject.Average();
    }

    private static string GetRangeLabel(string period, bool isYtd) =>
        isYtd && TryParsePeriod(period, out var date) && date.Month > 1
            ? $"Jan–{FormatPeriodLabel(period)}"
            : FormatPeriodLabel(period);

    private void NotifyStateChanged() => StateChanged?.Invoke();

    private sealed record MonthlyValue(string Period, string Project, double Value);
}

public sealed record AvailabilityValueRow(
    string Project,
    string Item,
    string Period,
    string Site,
    double? Actual,
    int RecordCount,
    int ActualCount,
    DateTime? LastUpdatedAt);

public sealed record AvailabilityOption(string Name, double? Score);

public sealed record AvailabilityTrendPoint(string Period, double Value, int ItemCount);

public sealed record AvailabilityTableRow(string Item, IReadOnlyList<double?> Cells, double Average);

public sealed record AvailabilityTableGroup(string Project, IReadOnlyList<AvailabilityTableRow> Rows);
