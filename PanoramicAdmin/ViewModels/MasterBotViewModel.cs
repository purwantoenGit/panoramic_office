using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class MasterBotViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ISnackbar snackbar,
    ILogger<MasterBotViewModel> logger)
{
    private static readonly IReadOnlyList<MasterBotOption> BotOptions =
    [
        new("mom", "MoM Project Issue")
    ];

    public event Action? StateChanged;
    public IReadOnlyList<MasterBotRow> Rules { get; private set; } = [];
    public IReadOnlyList<MasterBotRow> FilteredRules { get; private set; } = [];
    public IReadOnlyList<MasterBotOption> SupportedBots => BotOptions;
    public string SearchText { get; private set; } = string.Empty;
    public string? DatabaseError { get; private set; }
    public int? PendingDeleteId { get; private set; }
    public bool IsLoading { get; private set; } = true;
    public bool IsSaving { get; private set; }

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
            var rules = await db.MasterBots.AsNoTracking()
                .OrderBy(rule => rule.Id)
                .ToListAsync();
            Rules = rules.Select((rule, index) => new MasterBotRow(
                rule.Id,
                index + 1,
                GetBotName(rule.BotKey),
                rule.BotKey,
                rule.TriggerWords,
                rule.FilterValue,
                rule.Active)).ToArray();
            ApplyFilter();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load Master Bot rules.");
            DatabaseError = exception.Number == 208
                ? "Tabel Master Bot belum tersedia. Jalankan Database/Scripts/Create_MasterBot.sql."
                : "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Unable to load Master Bot rules because database configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Unable to load Master Bot rules because database connection configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public void Search(string? text)
    {
        SearchText = text ?? string.Empty;
        ApplyFilter();
        NotifyStateChanged();
    }

    public async Task CreateAsync(MasterBotInput input)
    {
        if (!TryNormalizeInput(input, out var normalized, out var validationMessage))
        {
            snackbar.Add(validationMessage, Severity.Warning);
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            db.MasterBots.Add(new MasterBot
            {
                BotKey = normalized.BotKey,
                TriggerWords = normalized.TriggerWords,
                FilterValue = normalized.FilterValue,
                Active = normalized.Active
            });
            await db.SaveChangesAsync();
            SearchText = string.Empty;
            snackbar.Add("Aturan Master Bot berhasil ditambahkan.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "menambahkan aturan Master Bot");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public async Task UpdateAsync(int id, MasterBotInput input)
    {
        if (!TryNormalizeInput(input, out var normalized, out var validationMessage))
        {
            snackbar.Add(validationMessage, Severity.Warning);
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var rule = await db.MasterBots.SingleOrDefaultAsync(item => item.Id == id);
            if (rule is null)
            {
                snackbar.Add("Aturan Master Bot tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            rule.BotKey = normalized.BotKey;
            rule.TriggerWords = normalized.TriggerWords;
            rule.FilterValue = normalized.FilterValue;
            rule.Active = normalized.Active;
            await db.SaveChangesAsync();
            snackbar.Add("Aturan Master Bot berhasil diperbarui.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "mengubah aturan Master Bot");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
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

    public async Task DeleteAsync(int id)
    {
        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var rule = await db.MasterBots.SingleOrDefaultAsync(item => item.Id == id);
            if (rule is null)
            {
                snackbar.Add("Aturan Master Bot tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            db.MasterBots.Remove(rule);
            await db.SaveChangesAsync();
            PendingDeleteId = null;
            snackbar.Add("Aturan Master Bot berhasil dihapus.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "menghapus aturan Master Bot");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    private void ApplyFilter()
    {
        FilteredRules = Rules
            .Where(rule =>
                rule.BotName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                rule.TriggerWords.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                rule.FilterValue.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            .Select((rule, index) => rule with { No = index + 1 })
            .ToArray();
    }

    private static bool TryNormalizeInput(
        MasterBotInput input,
        out MasterBotInput normalized,
        out string validationMessage)
    {
        var option = BotOptions.FirstOrDefault(bot =>
            string.Equals(bot.Key, input.BotKey, StringComparison.OrdinalIgnoreCase));
        if (option is null)
        {
            normalized = input;
            validationMessage = "Pilih bot yang valid.";
            return false;
        }

        var words = (input.TriggerWords ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (words.Length == 0)
        {
            normalized = input;
            validationMessage = "Kata pemicu wajib diisi.";
            return false;
        }
        if (words.Any(word => word.Length > 80))
        {
            normalized = input;
            validationMessage = "Setiap kata pemicu maksimal 80 karakter.";
            return false;
        }

        var triggerWords = string.Join(',', words.Select(word => word.ToLowerInvariant()));
        if (triggerWords.Length > 500)
        {
            normalized = input;
            validationMessage = "Gabungan kata pemicu maksimal 500 karakter.";
            return false;
        }

        var filterValue = (input.FilterValue ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(filterValue))
        {
            normalized = input;
            validationMessage = "Filter Project/Status wajib diisi.";
            return false;
        }
        if (filterValue.Length > 100)
        {
            normalized = input;
            validationMessage = "Filter Project/Status maksimal 100 karakter.";
            return false;
        }

        normalized = new MasterBotInput(option.Key, triggerWords, filterValue, input.Active);
        validationMessage = string.Empty;
        return true;
    }

    private static string GetBotName(string botKey) =>
        BotOptions.FirstOrDefault(bot =>
            string.Equals(bot.Key, botKey, StringComparison.OrdinalIgnoreCase))?.Name ?? botKey;

    private void HandlePersistenceError(Exception exception, string operation)
    {
        if (exception.GetBaseException() is SqlException { Number: 208 })
        {
            logger.LogError(exception, "The Master Bot table is missing while {Operation}.", operation);
            DatabaseError = "Tabel Master Bot belum tersedia. Jalankan Database/Scripts/Create_MasterBot.sql.";
            snackbar.Add(DatabaseError, Severity.Error);
        }
        else if (exception.GetBaseException() is SqlException)
        {
            logger.LogError(exception, "SQL Server error while {Operation}.", operation);
            DatabaseError = "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
            snackbar.Add(DatabaseError, Severity.Error);
        }
        else if (exception is InvalidOperationException or ArgumentException)
        {
            logger.LogError(exception, "Database configuration error while {Operation}.", operation);
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
            snackbar.Add(DatabaseError, Severity.Error);
        }
        else
        {
            logger.LogError(exception, "Failed while {Operation}.", operation);
            snackbar.Add("Aturan Master Bot gagal disimpan. Periksa data dan coba lagi.", Severity.Error);
        }

        NotifyStateChanged();
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();
}

public sealed record MasterBotOption(string Key, string Name);
public sealed record MasterBotRow(
    int Id,
    int No,
    string BotName,
    string BotKey,
    string TriggerWords,
    string FilterValue,
    bool Active);
public sealed record MasterBotInput(string BotKey, string TriggerWords, string FilterValue, bool Active);
