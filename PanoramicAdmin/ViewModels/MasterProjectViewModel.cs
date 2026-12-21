using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class MasterProjectViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ISnackbar snackbar,
    ILogger<MasterProjectViewModel> logger)
{
    public event Action? StateChanged;

    public IReadOnlyList<ProjectRow> Projects { get; private set; } = [];
    public IReadOnlyList<ProjectRow> FilteredProjects { get; private set; } = [];
    public IReadOnlyList<string> MasterStreams { get; private set; } = [];
    public IReadOnlyList<string> MasterCategoryProjects { get; private set; } = [];

    public string SearchText { get; private set; } = string.Empty;
    public int? EditingProjectId { get; private set; }
    public int? PendingDeleteId { get; private set; }
    public string EditName { get; set; } = string.Empty;
    public string EditLogoIcon { get; set; } = ProjectLogoCatalog.DefaultKey;
    public string EditStream { get; set; } = string.Empty;
    public string EditCategoryProject { get; set; } = string.Empty;
    public string? EditError { get; private set; }
    public string? DatabaseError { get; private set; }
    public bool IsLoading { get; private set; } = true;
    public bool IsSaving { get; private set; }

    public async Task LoadAsync()
    {
        IsLoading = true;
        DatabaseError = null;
        MasterStreams = [];
        MasterCategoryProjects = [];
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
            await RefreshMasterOptionsAsync(db);

            var projects = await db.Projects
                .AsNoTracking()
                .OrderBy(project => project.Stream)
                .ThenBy(project => project.Name)
                .ThenBy(project => project.Id)
                .ToListAsync();

            // Site project diambil dari rencana Big Bang Project (bukan lagi diisi di Master Project).
            var planSites = (await db.BigBangPlans
                    .AsNoTracking()
                    .Where(plan => plan.Year == BigBangStore.PlanYear)
                    .Select(plan => new { plan.ProjectId, plan.SiteName })
                    .ToListAsync())
                .GroupBy(plan => plan.ProjectId)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(plan => plan.SiteName)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .ToArray());

            Projects = projects
                .Select((project, index) => new ProjectRow(
                    project.Id,
                    index + 1,
                    project.Name,
                    project.LogoIcon,
                    project.Stream,
                    project.CategoryProject,
                    planSites.GetValueOrDefault(project.Id) ?? []))
                .ToList();
            ApplyFilter();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load master projects because SQL Server is unavailable.");
            DatabaseError = "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Unable to load master projects because database configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Unable to load master projects because the database connection configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public async Task RefreshMasterOptionsAsync()
    {
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            await RefreshMasterOptionsAsync(db);
            NotifyStateChanged();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to refresh master project options.");
            DatabaseError = "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
            NotifyStateChanged();
        }
    }

    private async Task RefreshMasterOptionsAsync(AppDbContext db)
    {
        MasterStreams = await db.MasterStreams
            .AsNoTracking()
            .OrderBy(stream => stream.NamaStream)
            .Select(stream => stream.NamaStream)
            .ToListAsync();
        MasterCategoryProjects = await db.MasterCategoryProjects
            .AsNoTracking()
            .OrderBy(category => category.CategoryProject)
            .Select(category => category.CategoryProject)
            .ToListAsync();
    }

    public void Search(string? text)
    {
        SearchText = text ?? string.Empty;
        ApplyFilter();
        NotifyStateChanged();
    }

    private void ApplyFilter()
    {
        FilteredProjects = string.IsNullOrWhiteSpace(SearchText)
            ? Projects
            : Projects.Where(project =>
                    project.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    project.Stream.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    project.CategoryProject.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    project.Sites.Any(site => site.Contains(SearchText, StringComparison.OrdinalIgnoreCase)))
                .ToList();
    }

    public bool IsAvailableStream(string? stream) =>
        !string.IsNullOrWhiteSpace(stream) &&
        MasterStreams.Contains(stream, StringComparer.Ordinal);

    public bool IsAvailableCategoryProject(string? categoryProject) =>
        !string.IsNullOrWhiteSpace(categoryProject) &&
        MasterCategoryProjects.Contains(categoryProject, StringComparer.Ordinal);

    public async Task CreateAsync(ProjectInput input)
    {
        if (!ProjectLogoCatalog.IsValidKey(input.LogoIcon))
        {
            snackbar.Add("Pilih logo project dari daftar ikon yang tersedia.", Severity.Warning);
            return;
        }

        if (!IsAvailableStream(input.Stream))
        {
            snackbar.Add("Pilih stream yang tersedia dari Master Stream.", Severity.Warning);
            return;
        }

        if (!IsAvailableCategoryProject(input.CategoryProject))
        {
            snackbar.Add("Pilih kategori project yang tersedia dari Master Category Project.", Severity.Warning);
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            if (!await db.MasterStreams.AnyAsync(stream => stream.NamaStream == input.Stream))
            {
                snackbar.Add("Stream tidak lagi tersedia. Buka kembali form dan pilih stream terbaru.", Severity.Warning);
                await LoadAsync();
                return;
            }

            if (!await db.MasterCategoryProjects.AnyAsync(category => category.CategoryProject == input.CategoryProject))
            {
                snackbar.Add("Kategori project tidak lagi tersedia. Buka kembali form dan pilih kategori terbaru.", Severity.Warning);
                await LoadAsync();
                return;
            }

            db.Projects.Add(new Project
            {
                Name = input.Name,
                LogoIcon = input.LogoIcon,
                Stream = input.Stream,
                CategoryProject = input.CategoryProject
            });
            await db.SaveChangesAsync();

            SearchText = string.Empty;
            snackbar.Add("Project berhasil ditambahkan.", Severity.Success);
            await LoadAsync();
        }
        catch (DbUpdateException exception)
        {
            if (exception.GetBaseException() is SqlException)
            {
                SetSaveDatabaseError(exception, "SQL Server gagal menyimpan project baru.");
            }
            else
            {
                logger.LogError(exception, "Failed to save a new master project.");
                snackbar.Add("Project gagal disimpan. Periksa data dan coba lagi.", Severity.Error);
            }
        }
        catch (SqlException exception)
        {
            SetSaveDatabaseError(exception, "SQL Server tidak dapat dihubungi saat menambahkan project.");
        }
        catch (InvalidOperationException exception)
        {
            SetSaveConfigurationError(exception, "menambahkan project");
        }
        catch (ArgumentException exception)
        {
            SetSaveConfigurationError(exception, "menambahkan project");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public void BeginEdit(ProjectRow project)
    {
        if (MasterStreams.Count == 0 || MasterCategoryProjects.Count == 0)
        {
            return;
        }

        EditingProjectId = project.Id;
        PendingDeleteId = null;
        EditName = project.Name;
        EditLogoIcon = ProjectLogoCatalog.IsValidKey(project.LogoIcon)
            ? project.LogoIcon
            : ProjectLogoCatalog.DefaultKey;
        EditStream = project.Stream;
        EditCategoryProject = project.CategoryProject;
        EditError = null;
        NotifyStateChanged();
    }

    public async Task SaveEditAsync(int id)
    {
        if (string.IsNullOrWhiteSpace(EditName) ||
            !IsAvailableStream(EditStream) ||
            !IsAvailableCategoryProject(EditCategoryProject) ||
            !ProjectLogoCatalog.IsValidKey(EditLogoIcon))
        {
            EditError = "Nama, logo project, stream, dan kategori dari daftar master harus diisi.";
            NotifyStateChanged();
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            if (!await db.MasterStreams.AnyAsync(stream => stream.NamaStream == EditStream))
            {
                EditError = "Stream tidak lagi tersedia. Pilih stream terbaru dari daftar.";
                await LoadAsync();
                return;
            }

            if (!await db.MasterCategoryProjects.AnyAsync(category => category.CategoryProject == EditCategoryProject))
            {
                EditError = "Kategori project tidak lagi tersedia. Pilih kategori terbaru dari daftar.";
                await LoadAsync();
                return;
            }

            var project = await db.Projects
                .SingleOrDefaultAsync(item => item.Id == id);

            if (project is null)
            {
                snackbar.Add("Project tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            project.Name = EditName.Trim();
            project.LogoIcon = EditLogoIcon;
            project.Stream = EditStream.Trim();
            project.CategoryProject = EditCategoryProject;

            await db.SaveChangesAsync();
            EditingProjectId = null;
            EditError = null;
            snackbar.Add("Perubahan project berhasil disimpan.", Severity.Success);
            await LoadAsync();
        }
        catch (DbUpdateException exception)
        {
            if (exception.GetBaseException() is SqlException)
            {
                SetSaveDatabaseError(exception, "SQL Server gagal menyimpan perubahan project.");
            }
            else
            {
                logger.LogError(exception, "Failed to update master project {ProjectId}.", id);
                snackbar.Add("Perubahan project gagal disimpan. Periksa data dan coba lagi.", Severity.Error);
            }
        }
        catch (SqlException exception)
        {
            SetSaveDatabaseError(exception, "SQL Server tidak dapat dihubungi saat mengubah project.");
        }
        catch (InvalidOperationException exception)
        {
            SetSaveConfigurationError(exception, "mengubah project");
        }
        catch (ArgumentException exception)
        {
            SetSaveConfigurationError(exception, "mengubah project");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public void CancelEdit()
    {
        EditingProjectId = null;
        EditError = null;
        NotifyStateChanged();
    }

    public void RequestDelete(int id)
    {
        EditingProjectId = null;
        PendingDeleteId = id;
        NotifyStateChanged();
    }

    public void CancelDelete()
    {
        PendingDeleteId = null;
        NotifyStateChanged();
    }

    public async Task DeleteProjectAsync(int id)
    {
        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var project = await db.Projects.FindAsync(id);

            if (project is null)
            {
                PendingDeleteId = null;
                snackbar.Add("Project tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            db.Projects.Remove(project);
            await db.SaveChangesAsync();

            PendingDeleteId = null;
            snackbar.Add("Project berhasil dihapus.", Severity.Success);
            await LoadAsync();
        }
        catch (DbUpdateException exception)
        {
            if (exception.GetBaseException() is SqlException)
            {
                SetSaveDatabaseError(exception, "SQL Server gagal menghapus project.");
            }
            else
            {
                logger.LogError(exception, "Failed to delete master project {ProjectId}.", id);
                snackbar.Add("Project gagal dihapus. Periksa relasi data dan coba lagi.", Severity.Error);
            }
        }
        catch (SqlException exception)
        {
            SetSaveDatabaseError(exception, "SQL Server tidak dapat dihubungi saat menghapus project.");
        }
        catch (InvalidOperationException exception)
        {
            SetSaveConfigurationError(exception, "menghapus project");
        }
        catch (ArgumentException exception)
        {
            SetSaveConfigurationError(exception, "menghapus project");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public async Task<bool> PrepareCreateDialogAsync()
    {
        await LoadAsync();
        if (DatabaseError is not null)
        {
            snackbar.Add(DatabaseError, Severity.Error);
            return false;
        }

        if (MasterStreams.Count == 0)
        {
            snackbar.Add("Tambahkan stream di halaman Master Stream sebelum membuat project.", Severity.Warning);
            return false;
        }

        if (MasterCategoryProjects.Count == 0)
        {
            snackbar.Add("Tambahkan kategori project di halaman Master Category Project sebelum membuat project.", Severity.Warning);
            return false;
        }

        return true;
    }

    private void SetSaveDatabaseError(Exception exception, string logMessage)
    {
        logger.LogError(exception, "{DatabaseError}", logMessage);
        DatabaseError = "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
        snackbar.Add(DatabaseError, Severity.Error);
    }

    private void SetSaveConfigurationError(Exception exception, string operation)
    {
        logger.LogError(exception, "Database configuration error while {Operation}.", operation);
        DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        snackbar.Add(DatabaseError, Severity.Error);
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();
}

public sealed record ProjectRow(
    int Id,
    int No,
    string Name,
    string LogoIcon,
    string Stream,
    string CategoryProject,
    string[] Sites);
