using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class DivisionKpiViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ISnackbar snackbar,
    ILogger<DivisionKpiViewModel> logger)
{
    private List<DivisionKpiIndicator> _indicators = [];

    public event Action? StateChanged;

    public IReadOnlyList<DivisionKpiIndicator> Indicators => _indicators;
    public IReadOnlyList<KpiPerspectiveGroup> FilteredPerspectives { get; private set; } = [];
    public IReadOnlyList<int> AvailableYears { get; private set; } = [DateTime.Today.Year];
    public int SelectedYear { get; private set; } = DateTime.Today.Year;
    public string SelectedMonth { get; private set; } = "November";
    public string SearchText { get; private set; } = string.Empty;
    public string? DatabaseError { get; private set; }
    public bool IsLoading { get; private set; } = true;
    public bool IsSaving { get; private set; }
    public int? PendingDeleteId { get; private set; }
    public decimal TotalWeight => _indicators.Sum(indicator => indicator.Weight);
    public int PerspectiveCount => _indicators
        .Select(indicator => indicator.Perspective)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Count();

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
            var years = await db.DivisionKpiIndicators.AsNoTracking()
                .Select(indicator => indicator.Year)
                .Distinct()
                .ToListAsync();
            var firstSelectableYear = Math.Max(2000, SelectedYear - 5);
            var selectableYears = Enumerable.Range(
                firstSelectableYear,
                SelectedYear + 5 - firstSelectableYear + 1);
            AvailableYears = years.Concat(selectableYears)
                .Distinct()
                .OrderByDescending(year => year)
                .ToList();
            _indicators = await db.DivisionKpiIndicators.AsNoTracking()
                .Where(indicator => indicator.Year == SelectedYear)
                .OrderBy(indicator => indicator.Perspective)
                .ThenBy(indicator => indicator.Id)
                .ToListAsync();
            ApplyFilter();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load division KPIs for {Year}.", SelectedYear);
            DatabaseError = exception.Number == 208
                ? "Tabel KPI Divisi belum tersedia. Jalankan Database/Scripts/Create_KpiDivisi.sql, lalu coba lagi."
                : "Database KPI Divisi tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Unable to load division KPIs because database configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Unable to load division KPIs because database connection configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public async Task SelectYearAsync(int year)
    {
        if (year == SelectedYear)
        {
            return;
        }

        SelectedYear = year;
        PendingDeleteId = null;
        await LoadAsync();
    }

    public void Search(string? text)
    {
        SearchText = text ?? string.Empty;
        ApplyFilter();
        NotifyStateChanged();
    }

    public void RequestDelete(int id)
    {
        PendingDeleteId = id;
        NotifyStateChanged();
    }

    public void CancelDelete()
    {
        PendingDeleteId = null;
        NotifyStateChanged();
    }

    public async Task SaveAsync(DivisionKpiInput input, int? id = null)
    {
        input.Year = SelectedYear;
        if (!TryNormalize(input, out var error))
        {
            snackbar.Add(error, Severity.Warning);
            return;
        }

        if (_indicators.Any(indicator =>
                indicator.Id != id &&
                string.Equals(indicator.Perspective, input.Perspective, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(indicator.Indicator, input.Indicator, StringComparison.OrdinalIgnoreCase)))
        {
            snackbar.Add("Indikator tersebut sudah terdaftar pada perspektif dan tahun ini.", Severity.Warning);
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            DivisionKpiIndicator indicator;
            if (id is null)
            {
                indicator = new DivisionKpiIndicator();
                db.DivisionKpiIndicators.Add(indicator);
            }
            else
            {
                indicator = await db.DivisionKpiIndicators
                    .SingleOrDefaultAsync(item => item.Id == id && item.Year == SelectedYear) ??
                    throw new InvalidOperationException("Indikator KPI tidak ditemukan pada tahun terpilih.");
            }

            indicator.Year = input.Year;
            indicator.Perspective = input.Perspective;
            indicator.Indicator = input.Indicator;
            indicator.Unit = input.Unit;
            indicator.Weight = input.Weight;
            indicator.SemesterTarget = input.SemesterTarget;
            indicator.YearTarget = input.YearTarget;
            indicator.Formula = input.Formula;
            await db.SaveChangesAsync();

            PendingDeleteId = null;
            snackbar.Add(id is null
                ? "Indikator KPI berhasil ditambahkan."
                : "Perubahan indikator KPI berhasil disimpan.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception,
                id is null ? "menambahkan indikator KPI" : "mengubah indikator KPI",
                "Indikator KPI gagal disimpan. Periksa data dan coba lagi.");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public async Task DeleteAsync(int id)
    {
        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var indicator = await db.DivisionKpiIndicators
                .SingleOrDefaultAsync(item => item.Id == id && item.Year == SelectedYear);
            if (indicator is null)
            {
                snackbar.Add("Indikator KPI tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            db.DivisionKpiIndicators.Remove(indicator);
            await db.SaveChangesAsync();
            PendingDeleteId = null;
            snackbar.Add("Indikator KPI berhasil dihapus.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "menghapus indikator KPI",
                "Indikator KPI gagal dihapus. Coba lagi.");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    private static bool TryNormalize(DivisionKpiInput input, out string error)
    {
        input.Perspective = input.Perspective.Trim();
        input.Indicator = input.Indicator.Trim();
        input.Unit = input.Unit.Trim();
        input.SemesterTarget = input.SemesterTarget.Trim();
        input.YearTarget = input.YearTarget.Trim();
        input.Formula = input.Formula.Trim();

        error = input.Year is < 2000 or > 9999
            ? "Tahun KPI harus berada pada rentang 2000-9999."
            : string.IsNullOrWhiteSpace(input.Perspective)
                ? "Perspektif wajib diisi."
                : string.IsNullOrWhiteSpace(input.Indicator)
                    ? "Nama indikator wajib diisi."
                    : string.IsNullOrWhiteSpace(input.Unit)
                        ? "Unit wajib diisi."
                        : input.Weight is < 0 or > 100
                            ? "Bobot harus berada di antara 0 dan 100."
                            : string.IsNullOrWhiteSpace(input.SemesterTarget)
                                ? "Target Semester I wajib diisi."
                                : string.IsNullOrWhiteSpace(input.YearTarget)
                                    ? "Target akhir tahun wajib diisi."
                                    : string.IsNullOrWhiteSpace(input.Formula)
                                        ? "Formula wajib diisi."
                                        : input.Perspective.Length > 100
                                            ? "Nama perspektif maksimal 100 karakter."
                                            : input.Indicator.Length > 250
                                                ? "Nama indikator maksimal 250 karakter."
                                                : input.Unit.Length > 50
                                                    ? "Unit maksimal 50 karakter."
                                                    : input.SemesterTarget.Length > 1000 ||
                                                      input.YearTarget.Length > 1000
                                                        ? "Target maksimal 1000 karakter."
                                                        : input.Formula.Length > 30
                                                            ? "Formula maksimal 30 karakter."
                                                            : string.Empty;

        return error.Length == 0;
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();
        FilteredPerspectives = _indicators
            .Where(indicator => string.IsNullOrWhiteSpace(search)
                || indicator.Indicator.Contains(search, StringComparison.OrdinalIgnoreCase)
                || indicator.Perspective.Contains(search, StringComparison.OrdinalIgnoreCase))
            .GroupBy(indicator => indicator.Perspective, StringComparer.OrdinalIgnoreCase)
            .Select(group => new KpiPerspectiveGroup(group.Key, group.ToList()))
            .ToList();
    }

    private void HandlePersistenceError(Exception exception, string operation, string fallbackMessage)
    {
        if (exception.GetBaseException() is SqlException sqlException)
        {
            if (sqlException.Number is 2601 or 2627)
            {
                logger.LogWarning(exception, "Duplicate division KPI rejected while {Operation}.", operation);
                snackbar.Add("Indikator tersebut sudah terdaftar pada perspektif dan tahun ini.", Severity.Warning);
                return;
            }

            logger.LogError(exception, "SQL Server error while {Operation}.", operation);
            DatabaseError = sqlException.Number == 208
                ? "Tabel KPI Divisi belum tersedia. Jalankan Database/Scripts/Create_KpiDivisi.sql, lalu coba lagi."
                : "Database KPI Divisi tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
            snackbar.Add(DatabaseError, Severity.Error);
        }
        else if (exception is InvalidOperationException or ArgumentException)
        {
            logger.LogError(exception, "Database configuration or data error while {Operation}.", operation);
            snackbar.Add(exception is InvalidOperationException
                ? exception.Message
                : "Konfigurasi koneksi database tidak valid.", Severity.Error);
        }
        else
        {
            logger.LogError(exception, "Failed while {Operation}.", operation);
            snackbar.Add(fallbackMessage, Severity.Error);
        }
        NotifyStateChanged();
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();
}

public sealed record KpiPerspectiveGroup(string Name, IReadOnlyList<DivisionKpiIndicator> Items);
