using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class FeatureAvailabilityViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ILogger<FeatureAvailabilityViewModel> logger)
{
    private const int TrendPeriodLimit = 12;
    private const double AvailabilityTarget = 90;
    private const double TrendPlotLeft = 78;
    private const double TrendPlotRightPadding = 24;
    private const double TrendPlotTop = 30;
    private const double TrendPlotBottom = 246;
    private string[] _mtdTrendLabels = [];
    private double[] _mtdTrendValues = [];
    private string[] _ytdTrendLabels = [];
    private double[] _ytdTrendValues = [];
    private IReadOnlyList<FeatureAvailabilityProjectValue> _mtdComparisonPoints = [];
    private IReadOnlyList<FeatureAvailabilityProjectValue> _ytdComparisonPoints = [];
    private List<FeatureAvailabilityDetailRow> _detailRows = [];
    private Dictionary<string, HashSet<string>> _masterProjectSites = new(StringComparer.OrdinalIgnoreCase);
    private string _detailSortColumn = "project";
    private bool _detailSortAscending = true;

    public event Action? StateChanged;

    public IReadOnlyList<string> AvailableSites { get; private set; } = [];
    public IReadOnlyList<string> AvailablePeriods { get; private set; } = [];
    public IReadOnlyList<string> AvailableProjects { get; private set; } = [];
    public IReadOnlyList<string> DetailSites { get; private set; } = [];
    public string SelectedSite { get; private set; } = string.Empty;
    public string SelectedPeriod { get; private set; } = string.Empty;
    public string SelectedProject { get; private set; } = string.Empty;
    public double? MtdActual { get; private set; }
    public double? YtdActual { get; private set; }
    public double? MtdTarget { get; private set; }
    public double? YtdTarget { get; private set; }
    public int MtdRecordCount { get; private set; }
    public int MtdActualCount { get; private set; }
    public DateTime? LastUpdatedAt { get; private set; }
    public bool IsYtdTrend { get; private set; }
    public bool IsYtdComparison { get; private set; }
    public bool IsYtdDetail { get; private set; } = true;
    public string DetailSearch { get; private set; } = string.Empty;
    public int DetailPage { get; private set; } = 1;
    public int DetailPageSize { get; private set; } = 10;
    public string MtdActualLabel => FormatNumber(MtdActual);
    public string YtdActualLabel => FormatNumber(YtdActual);
    public string MtdTargetLabel => FormatNumber(MtdTarget);
    public string YtdTargetLabel => FormatNumber(YtdTarget);
    public string TargetAvailabilityLabel => FormatNumber(AvailabilityTarget);
    public double TargetAvailability => AvailabilityTarget;
    public string MtdGapLabel => FormatGap(MtdActual, MtdTarget);
    public string YtdGapLabel => FormatGap(YtdActual, YtdTarget);
    public string MtdStatusLabel => GetStatusLabel(MtdActual, MtdTarget);
    public string YtdStatusLabel => GetStatusLabel(YtdActual, YtdTarget);
    public Color MtdStatusColor => GetStatusColor(MtdActual, MtdTarget);
    public Color YtdStatusColor => GetStatusColor(YtdActual, YtdTarget);
    public string YtdPeriodRangeLabel => GetYtdPeriodRangeLabel(SelectedPeriod);
    public double MtdProgress => Math.Clamp(MtdActual ?? 0, 0, 100);
    public double YtdProgress => Math.Clamp(YtdActual ?? 0, 0, 100);
    public string MtdCoverageLabel => MtdRecordCount == 0
        ? "Data aktual belum tersedia"
        : $"Data aktual: {MtdActualCount:N0} dari {MtdRecordCount:N0} record ({MtdActualCount * 100d / MtdRecordCount:0.0}%)";
    public string LastUpdatedLabel => LastUpdatedAt is null
        ? "Waktu pembaruan tidak tersedia"
        : $"Diperbarui {LastUpdatedAt.Value.ToString("dd MMM yyyy, HH:mm", CultureInfo.GetCultureInfo("id-ID"))}";
    public string CurrentPeriodLabel => FormatPeriodLabel(SelectedPeriod);
    public string? DatabaseError { get; private set; }
    public bool IsLoading { get; private set; } = true;
    public IReadOnlyList<FeatureAvailabilityTrendPoint> TrendPoints { get; private set; } = [];
    public IReadOnlyList<FeatureAvailabilityTrendTick> TrendAxisTicks { get; private set; } = [];
    public string TrendLinePoints { get; private set; } = string.Empty;
    public int TrendChartWidth => Math.Max(720, 108 + TrendPoints.Count * 58);
    public int TrendChartHeight => 280;
    public IReadOnlyList<FeatureAvailabilityProjectValue> ComparisonPoints { get; private set; } = [];
    public int ComparisonChartWidth => Math.Max(680, 72 + ComparisonPoints.Count * 78);
    public IReadOnlyList<FeatureAvailabilityDetailRow> FilteredDetailRows { get; private set; } = [];
    public IReadOnlyList<FeatureAvailabilityDetailRow> PagedDetailRows =>
        FilteredDetailRows.Skip((DetailPage - 1) * DetailPageSize).Take(DetailPageSize).ToList();
    public IReadOnlyList<int> DetailPageSizes { get; } = [10, 25, 50];
    public int DetailPageCount => Math.Max(1, (FilteredDetailRows.Count + DetailPageSize - 1) / DetailPageSize);
    public int DetailFirstRow => FilteredDetailRows.Count == 0 ? 0 : (DetailPage - 1) * DetailPageSize + 1;
    public int DetailLastRow => Math.Min(DetailPage * DetailPageSize, FilteredDetailRows.Count);
    public string DetailSortIndicator(string column) =>
        _detailSortColumn == column ? (_detailSortAscending ? "↑" : "↓") : string.Empty;
    public string DetailSummaryLabel
    {
        get
        {
            var rows = IsYtdDetail
                ? _detailRows
                : _detailRows.Where(row => row.Period == SelectedPeriod).ToList();
            var totalCells = rows.Count * DetailSites.Count;
            var actualCells = rows.Sum(row => DetailSites.Count(site =>
                row.ActualBySite.TryGetValue(site, out var value) && value.HasValue));
            return $"{rows.Count:N0} baris · {actualCells:N0} dari {totalCells:N0} nilai tersedia";
        }
    }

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
            _masterProjectSites = masterProjects
                .GroupBy(project => project.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.SelectMany(project => project.Sites)
                        .Select(site => site.Name.Trim())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase);

            var records = db.FeatureAvailabilityRecords.AsNoTracking();
            var actualDimensions = await records
                .Where(record => record.Actual.HasValue)
                .Select(record => new FeatureAvailabilityDataDimension(
                    record.Project,
                    record.Site,
                    record.Period))
                .ToListAsync();
            var configuredDimensions = actualDimensions
                .Where(dimension => IsMasterProjectSite(dimension.Project, dimension.Site))
                .ToList();
            AvailableSites = configuredDimensions
                .Select(dimension => dimension.Site)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(site => site, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (!AvailableSites.Contains(SelectedSite, StringComparer.Ordinal))
            {
                SelectedSite = string.Empty;
            }

            var siteDimensions = string.IsNullOrEmpty(SelectedSite)
                ? configuredDimensions
                : configuredDimensions.Where(dimension =>
                    string.Equals(dimension.Site, SelectedSite, StringComparison.OrdinalIgnoreCase)).ToList();
            AvailablePeriods = siteDimensions
                .Select(dimension => dimension.Period)
                .Distinct()
                .OrderByDescending(period => period)
                .ToList();
            if (!AvailablePeriods.Contains(SelectedPeriod, StringComparer.Ordinal))
            {
                SelectedPeriod = AvailablePeriods.FirstOrDefault() ?? string.Empty;
            }

            AvailableProjects = siteDimensions
                .Select(dimension => dimension.Project)
                .Distinct()
                .OrderBy(project => project)
                .ToList();
            if (!AvailableProjects.Contains(SelectedProject, StringComparer.Ordinal))
            {
                SelectedProject = string.Empty;
            }

            await LoadDashboardDataAsync(records);
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load Feature Availability data.");
            DatabaseError = exception.Number == 208
                ? "Tabel dbo.kpi_feature_availability belum tersedia di db_panoramic."
                : "Database Feature Availability tidak dapat dihubungi. Periksa koneksi SQL Server.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Feature Availability database configuration or mapping is invalid.");
            DatabaseError = "Konfigurasi database Feature Availability tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Feature Availability database connection configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public Task SelectSiteAsync(string site)
    {
        SelectedSite = AvailableSites.Contains(site, StringComparer.Ordinal)
            ? site
            : string.Empty;
        SelectedProject = string.Empty;
        return LoadAsync();
    }

    public Task SelectPeriodAsync(string period)
    {
        SelectedPeriod = AvailablePeriods.Contains(period, StringComparer.Ordinal)
            ? period
            : AvailablePeriods.FirstOrDefault() ?? string.Empty;
        return LoadAsync();
    }

    public Task SelectProjectAsync(string project)
    {
        SelectedProject = AvailableProjects.Contains(project, StringComparer.Ordinal)
            ? project
            : string.Empty;
        return LoadAsync();
    }

    public void SetTrendMode(bool isYtd)
    {
        if (IsYtdTrend == isYtd)
        {
            return;
        }

        IsYtdTrend = isYtd;
        UpdateTrendChart();
        NotifyStateChanged();
    }

    public void SetComparisonMode(bool isYtd)
    {
        if (IsYtdComparison == isYtd)
        {
            return;
        }

        IsYtdComparison = isYtd;
        UpdateComparisonChart();
        NotifyStateChanged();
    }

    public void SetDetailMode(bool isYtd)
    {
        if (IsYtdDetail == isYtd)
        {
            return;
        }

        IsYtdDetail = isYtd;
        DetailPage = 1;
        ApplyDetailFilters();
        NotifyStateChanged();
    }

    public void SearchDetails(string? search)
    {
        DetailSearch = search ?? string.Empty;
        DetailPage = 1;
        ApplyDetailFilters();
        NotifyStateChanged();
    }

    public void SortDetails(string column)
    {
        if (column is not ("project" or "item" or "period"))
        {
            return;
        }

        if (_detailSortColumn == column)
        {
            _detailSortAscending = !_detailSortAscending;
        }
        else
        {
            _detailSortColumn = column;
            _detailSortAscending = column != "period";
        }

        DetailPage = 1;
        ApplyDetailFilters();
        NotifyStateChanged();
    }

    public void SetDetailPage(int page)
    {
        DetailPage = Math.Clamp(page, 1, DetailPageCount);
        NotifyStateChanged();
    }

    public void SetDetailPageSize(int pageSize)
    {
        if (!DetailPageSizes.Contains(pageSize))
        {
            return;
        }

        DetailPageSize = pageSize;
        DetailPage = 1;
        NotifyStateChanged();
    }

    public static string FormatDetailActual(double? value) =>
        value.HasValue ? $"{FormatNumber(value)}%" : "—";

    public static string GetDetailCellClass(double? value) =>
        !value.HasValue
            ? "feature-detail-value-empty"
            : value >= AvailabilityTarget
                ? "feature-detail-value-met"
                : "feature-detail-value-below";

    public static string FormatPeriodLabel(string period)
    {
        if (period.Length != 6 ||
            !DateTime.TryParseExact(period, "yyyyMM", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            return period;
        }

        return date.ToString("MMM yyyy", CultureInfo.GetCultureInfo("id-ID"));
    }

    private static string GetYtdPeriodRangeLabel(string period)
    {
        if (period.Length != 6 ||
            !DateTime.TryParseExact(period, "yyyyMM", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            return period;
        }

        return date.Month == 1
            ? date.ToString("MMM yyyy", CultureInfo.GetCultureInfo("id-ID"))
            : $"Jan–{date.ToString("MMM yyyy", CultureInfo.GetCultureInfo("id-ID"))}";
    }

    private IQueryable<FeatureAvailabilityRecord> FilterBySite(
        IQueryable<FeatureAvailabilityRecord> query) =>
        string.IsNullOrEmpty(SelectedSite)
            ? query
            : query.Where(record => record.Site == SelectedSite);

    private bool IsMasterProjectSite(string project, string site) =>
        _masterProjectSites.TryGetValue(project.Trim(), out var sites) &&
        sites.Contains(site.Trim());

    private async Task LoadDashboardDataAsync(IQueryable<FeatureAvailabilityRecord> records)
    {
        if (string.IsNullOrEmpty(SelectedPeriod))
        {
            ClearDashboardData();
            return;
        }

        var mtdPeriods = AvailablePeriods
            .Where(period => string.CompareOrdinal(period, SelectedPeriod) <= 0)
            .Take(TrendPeriodLimit)
            .ToArray();
        var yearPrefix = SelectedPeriod[..4];
        var ytdPeriods = AvailablePeriods
            .Where(period => period.StartsWith(yearPrefix, StringComparison.Ordinal) &&
                             string.CompareOrdinal(period, SelectedPeriod) <= 0)
            .ToArray();
        var periods = mtdPeriods
            .Concat(ytdPeriods)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var query = FilterBySite(records)
            .Where(record => record.Actual.HasValue && periods.Contains(record.Period));
        if (!string.IsNullOrEmpty(SelectedProject))
        {
            query = query.Where(record => record.Project == SelectedProject);
        }

        var sitePeriodAverages = await query
            .GroupBy(record => new { record.Period, record.Project, record.Site })
            .Select(group => new FeatureAvailabilitySitePeriodAverage(
                group.Key.Period,
                group.Key.Project,
                group.Key.Site,
                group.Average(record => record.Actual!.Value),
                group.Count()))
            .ToListAsync();
        var projectPeriodAverages = sitePeriodAverages
            .Where(value => IsMasterProjectSite(value.Project, value.Site))
            .GroupBy(value => new { value.Period, value.Project })
            .Select(group =>
            {
                var recordCount = group.Sum(value => value.RecordCount);
                return new FeatureAvailabilityPoint(
                    group.Key.Period,
                    group.Key.Project,
                    group.Sum(value => value.Average * value.RecordCount) / recordCount);
            })
            .ToList();

        var mtdTrend = projectPeriodAverages
            .GroupBy(point => point.Period)
            .Select(group => new
            {
                Period = group.Key,
                Average = group.Average(point => point.Average)
            })
            .OrderBy(point => point.Period)
            .ToList();
        _mtdTrendLabels = mtdTrend.Select(point => FormatPeriodLabel(point.Period)).ToArray();
        _mtdTrendValues = mtdTrend.Select(point => point.Average).ToArray();

        var ytdTrend = ytdPeriods
            .OrderBy(period => period)
            .Select(period => new
            {
                Period = period,
                Average = CalculateYtdAverage(projectPeriodAverages, period)
            })
            .Where(point => point.Average.HasValue)
            .ToList();
        _ytdTrendLabels = ytdTrend.Select(point => FormatPeriodLabel(point.Period)).ToArray();
        _ytdTrendValues = ytdTrend.Select(point => point.Average!.Value).ToArray();
        UpdateTrendChart();

        var currentPeriod = projectPeriodAverages
            .Where(point => point.Period == SelectedPeriod)
            .ToList();
        MtdActual = AverageAcrossProjects(currentPeriod);
        YtdActual = CalculateYtdAverage(projectPeriodAverages, SelectedPeriod);
        MtdTarget = AvailabilityTarget;
        YtdTarget = AvailabilityTarget;
        var ytdProjectAverages = CalculateYtdProjectAverages(projectPeriodAverages, SelectedPeriod);
        _mtdComparisonPoints = ToComparisonPoints(currentPeriod);
        _ytdComparisonPoints = ToComparisonPoints(ytdProjectAverages);
        UpdateComparisonChart();

        var currentRecords = FilterBySite(records)
            .Where(record => record.Period == SelectedPeriod);
        if (!string.IsNullOrEmpty(SelectedProject))
        {
            currentRecords = currentRecords.Where(record => record.Project == SelectedProject);
        }

        var coverageGroups = await currentRecords
            .GroupBy(record => new { record.Project, record.Site })
            .Select(group => new FeatureAvailabilityCoverageGroup(
                group.Key.Project,
                group.Key.Site,
                group.Count(),
                group.Count(record => record.Actual.HasValue),
                group.Max(record => record.UpdatedAt)))
            .ToListAsync();
        var configuredCoverage = coverageGroups
            .Where(group => IsMasterProjectSite(group.Project, group.Site))
            .ToList();
        MtdRecordCount = configuredCoverage.Sum(group => group.RecordCount);
        MtdActualCount = configuredCoverage.Sum(group => group.ActualCount);
        LastUpdatedAt = configuredCoverage
            .Select(group => group.LastUpdatedAt)
            .Max();

        await LoadDetailRowsAsync(records);
    }

    private async Task LoadDetailRowsAsync(IQueryable<FeatureAvailabilityRecord> records)
    {
        var yearPrefix = SelectedPeriod[..4];
        var periods = AvailablePeriods
            .Where(period => period.StartsWith(yearPrefix, StringComparison.Ordinal) &&
                             string.CompareOrdinal(period, SelectedPeriod) <= 0)
            .ToArray();
        var query = FilterBySite(records)
            .Where(record => periods.Contains(record.Period));
        if (!string.IsNullOrEmpty(SelectedProject))
        {
            query = query.Where(record => record.Project == SelectedProject);
        }

        var siteValues = await query
            .GroupBy(record => new { record.Project, record.Item, record.Period, record.Site })
            .Select(group => new FeatureAvailabilitySiteValue(
                group.Key.Project,
                group.Key.Item,
                group.Key.Period,
                group.Key.Site,
                group.Average(record => record.Actual)))
            .ToListAsync();
        _detailRows = siteValues
            .Where(value => IsMasterProjectSite(value.Project, value.Site))
            .GroupBy(value => new { value.Project, value.Item, value.Period })
            .Select(group => new FeatureAvailabilityDetailRow(
                group.Key.Project,
                group.Key.Item,
                group.Key.Period,
                group.ToDictionary(value => value.Site, value => value.Actual,
                    StringComparer.OrdinalIgnoreCase)))
            .Where(row => row.ActualBySite.Values.Any(value => value.HasValue))
            .ToList();
        DetailPage = 1;
        ApplyDetailFilters();
    }

    private void ClearDashboardData()
    {
        MtdActual = null;
        YtdActual = null;
        MtdTarget = null;
        YtdTarget = null;
        MtdRecordCount = 0;
        MtdActualCount = 0;
        LastUpdatedAt = null;
        _mtdTrendLabels = [];
        _mtdTrendValues = [];
        _ytdTrendLabels = [];
        _ytdTrendValues = [];
        _mtdComparisonPoints = [];
        _ytdComparisonPoints = [];
        _detailRows = [];
        DetailSites = [];
        FilteredDetailRows = [];
        DetailPage = 1;
        TrendPoints = [];
        TrendAxisTicks = [];
        TrendLinePoints = string.Empty;
        ComparisonPoints = [];
    }

    private void UpdateTrendChart()
    {
        var values = IsYtdTrend ? _ytdTrendValues : _mtdTrendValues;
        if (values.Length == 0)
        {
            TrendPoints = [];
            TrendAxisTicks = [];
            TrendLinePoints = string.Empty;
            return;
        }

        var scaleMin = Math.Max(0, Math.Floor(values.Min() / 10) * 10 - 10);
        var scaleMax = Math.Min(100, Math.Ceiling(values.Max() / 10) * 10 + 10);
        if (scaleMax - scaleMin < 20)
        {
            if (scaleMin == 0)
            {
                scaleMax = Math.Min(100, scaleMin + 20);
            }
            else if (scaleMax == 100)
            {
                scaleMin = Math.Max(0, scaleMax - 20);
            }
            else
            {
                scaleMin = Math.Max(0, scaleMin - 10);
                scaleMax = Math.Min(100, scaleMax + 10);
            }
        }

        var chartWidth = Math.Max(720, 108 + values.Length * 58);
        var plotRight = chartWidth - TrendPlotRightPadding;
        var plotWidth = plotRight - TrendPlotLeft;
        var plotHeight = TrendPlotBottom - TrendPlotTop;
        var xStep = values.Length == 1 ? 0 : plotWidth / (values.Length - 1);
        TrendPoints = values
            .Select((value, index) =>
            {
                var x = values.Length == 1
                    ? TrendPlotLeft + plotWidth / 2
                    : TrendPlotLeft + index * xStep;
                var y = TrendPlotTop + (scaleMax - value) / (scaleMax - scaleMin) * plotHeight;
                return new FeatureAvailabilityTrendPoint(
                    (IsYtdTrend ? _ytdTrendLabels : _mtdTrendLabels)[index],
                    value,
                    x,
                    y,
                    FormatNumber(value));
            })
            .ToList();
        TrendLinePoints = string.Join(" ", TrendPoints.Select(point =>
            $"{FormatChartCoordinate(point.X)},{FormatChartCoordinate(point.Y)}"));

        var tickStep = scaleMax - scaleMin > 40 && (scaleMax - scaleMin) % 20 == 0 ? 20 : 10;
        var ticks = new List<FeatureAvailabilityTrendTick>();
        for (var value = scaleMax; value >= scaleMin; value -= tickStep)
        {
            var y = TrendPlotTop + (scaleMax - value) / (scaleMax - scaleMin) * plotHeight;
            ticks.Add(new FeatureAvailabilityTrendTick(
                FormatNumber(value),
                y,
                value));
        }
        TrendAxisTicks = ticks;
    }

    private void UpdateComparisonChart()
    {
        ComparisonPoints = IsYtdComparison ? _ytdComparisonPoints : _mtdComparisonPoints;
    }

    private static IReadOnlyList<FeatureAvailabilityProjectValue> ToComparisonPoints(
        IEnumerable<FeatureAvailabilityPoint> actualPoints) =>
        actualPoints
            .OrderByDescending(point => point.Average)
            .Select(point => new FeatureAvailabilityProjectValue(point.Project, point.Average))
            .ToList();

    private static double? AverageAcrossProjects(IEnumerable<FeatureAvailabilityPoint> points)
    {
        var values = points.Select(point => point.Average).ToList();
        return values.Count == 0 ? null : values.Average();
    }

    private static double? CalculateYtdAverage(
        IEnumerable<FeatureAvailabilityPoint> points,
        string throughPeriod)
    {
        var projectAverages = CalculateYtdProjectAverages(points, throughPeriod)
            .Select(point => point.Average)
            .ToList();

        return projectAverages.Count == 0 ? null : projectAverages.Average();
    }

    private static List<FeatureAvailabilityPoint> CalculateYtdProjectAverages(
        IEnumerable<FeatureAvailabilityPoint> points,
        string throughPeriod)
    {
        var yearPrefix = throughPeriod[..4];
        return points
            .Where(point => point.Period.StartsWith(yearPrefix, StringComparison.Ordinal) &&
                            string.CompareOrdinal(point.Period, throughPeriod) <= 0)
            .GroupBy(point => point.Project)
            .Select(group => new FeatureAvailabilityPoint(
                throughPeriod,
                group.Key,
                group.Average(point => point.Average)))
            .ToList();
    }

    private static string FormatNumber(double? value) =>
        value?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—";

    private void ApplyDetailFilters()
    {
        IEnumerable<FeatureAvailabilityDetailRow> activeRows = IsYtdDetail
            ? _detailRows
            : _detailRows.Where(row => row.Period == SelectedPeriod);
        DetailSites = activeRows
            .SelectMany(row => row.ActualBySite
                .Where(siteValue => siteValue.Value.HasValue)
                .Select(siteValue => siteValue.Key))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(site => site, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        IEnumerable<FeatureAvailabilityDetailRow> rows = activeRows;
        var search = DetailSearch.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            rows = rows.Where(row =>
                row.Project.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.Item.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.Period.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                FormatPeriodLabel(row.Period).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.ActualBySite.Any(siteValue =>
                    siteValue.Value.HasValue &&
                    siteValue.Key.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        Func<FeatureAvailabilityDetailRow, string> selector = _detailSortColumn switch
        {
            "item" => row => row.Item,
            "period" => row => row.Period,
            _ => row => row.Project
        };
        var sorted = _detailSortAscending
            ? rows.OrderBy(selector, StringComparer.OrdinalIgnoreCase)
            : rows.OrderByDescending(selector, StringComparer.OrdinalIgnoreCase);
        FilteredDetailRows = sorted
            .ThenBy(row => row.Project, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Item, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(row => row.Period, StringComparer.Ordinal)
            .ToList();
        DetailPage = Math.Clamp(DetailPage, 1, DetailPageCount);
    }

    private static string FormatChartCoordinate(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatGap(double? actual, double? target)
    {
        if (!actual.HasValue || !target.HasValue)
        {
            return "Target belum tersedia";
        }

        return $"{(actual.Value - target.Value).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} pp dari target";
    }

    private static string GetStatusLabel(double? actual, double? target) =>
        !actual.HasValue || !target.HasValue
            ? "Data tidak tersedia"
            : actual >= target
                ? "Target tercapai"
                : "Di bawah target";

    private static Color GetStatusColor(double? actual, double? target) =>
        !actual.HasValue || !target.HasValue
            ? Color.Default
            : actual >= target
                ? Color.Success
                : Color.Warning;

    private void NotifyStateChanged() => StateChanged?.Invoke();

    private sealed record FeatureAvailabilityPoint(string Period, string Project, double Average);
    private sealed record FeatureAvailabilityDataDimension(string Project, string Site, string Period);
    private sealed record FeatureAvailabilitySitePeriodAverage(
        string Period,
        string Project,
        string Site,
        double Average,
        int RecordCount);
    private sealed record FeatureAvailabilityCoverageGroup(
        string Project,
        string Site,
        int RecordCount,
        int ActualCount,
        DateTime? LastUpdatedAt);
    private sealed record FeatureAvailabilitySiteValue(
        string Project,
        string Item,
        string Period,
        string Site,
        double? Actual);
}

public sealed record FeatureAvailabilityProjectValue(string Project, double Actual)
{
    public string ActualLabel => Actual.ToString("0.00", CultureInfo.InvariantCulture);
}

public sealed record FeatureAvailabilityTrendPoint(
    string PeriodLabel,
    double Actual,
    double X,
    double Y,
    string ActualLabel);

public sealed record FeatureAvailabilityTrendTick(string Label, double Y, double Value);

public sealed record FeatureAvailabilityDetailRow(
    string Project,
    string Item,
    string Period,
    IReadOnlyDictionary<string, double?> ActualBySite);
