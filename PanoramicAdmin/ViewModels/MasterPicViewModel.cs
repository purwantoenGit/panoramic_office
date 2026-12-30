using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using PanoramicAdmin.Models;
using PanoramicAdmin.Services;

namespace PanoramicAdmin.ViewModels;

public sealed class MasterPicViewModel(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IConfiguration configuration,
    ISnackbar snackbar,
    ILogger<MasterPicViewModel> logger)
{
    public event Action? StateChanged;

    public IReadOnlyList<MasterPicRow> Pics { get; private set; } = [];
    public IReadOnlyList<MasterPicRow> FilteredPics { get; private set; } = [];
    public IReadOnlyList<string> AvailableRoles { get; private set; } = [];
    public IReadOnlyList<string> AvailableDivisions { get; private set; } = [];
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
            AvailableRoles = await db.MasterRoles.AsNoTracking()
                .OrderBy(role => role.Roles)
                .Select(role => role.Roles)
                .ToListAsync();
            try
            {
                AvailableDivisions = await db.Divisions.AsNoTracking()
                    .Where(division => division.IsActive)
                    .OrderBy(division => division.Name)
                    .Select(division => division.Name)
                    .ToListAsync();
            }
            catch (SqlException exception)
            {
                // Tabel Master Division belum dibuat: PIC tetap bisa dikelola tanpa pilihan division.
                logger.LogWarning(exception, "Unable to load master divisions.");
                AvailableDivisions = [];
            }

            var pics = await db.MasterPics.AsNoTracking()
                .OrderBy(pic => pic.Nama)
                .ThenBy(pic => pic.Id)
                .ToListAsync();
            Pics = pics.Select((pic, index) =>
                new MasterPicRow(
                    pic.Id, index + 1, pic.Nama, pic.Role, pic.PhoneNumber, pic.WhatsAppId, pic.Email, pic.Division, pic.Nickname)).ToList();
            ApplyFilter();
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Unable to load master PICs because SQL Server is unavailable.");
            DatabaseError = "Database tidak dapat dihubungi. Periksa koneksi SQL Server, lalu coba lagi.";
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Unable to load master PICs because database configuration is invalid.");
            DatabaseError = "Konfigurasi koneksi database tidak valid. Periksa pengaturan PanoramicDb.";
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Unable to load master PICs because database connection configuration is invalid.");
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

    private void ApplyFilter()
    {
        FilteredPics = Pics
            .Where(pic =>
                pic.Nama.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                (pic.Nickname?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                pic.Role.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                (pic.Division?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (pic.PhoneNumber?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (pic.Email?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false))
            .Select((pic, index) => pic with { No = index + 1 })
            .ToList();
    }

    public async Task CreateAsync(MasterPicInput input)
    {
        var nama = input.Nama.Trim();
        var role = input.Role.Trim();
        if (string.IsNullOrWhiteSpace(nama) || nama.Length > 150 ||
            string.IsNullOrWhiteSpace(role) || !AvailableRoles.Contains(role, StringComparer.Ordinal))
        {
            var message = string.IsNullOrWhiteSpace(nama)
                ? "Nama wajib diisi."
                : nama.Length > 150
                    ? "Nama maksimal 150 karakter."
                    : string.IsNullOrWhiteSpace(role)
                        ? "Role wajib dipilih."
                        : "Pilih role yang tersedia dari Master Roles.";
            snackbar.Add(message, Severity.Warning);
            return;
        }

        if (!TryNormalizeContacts(input, out var email, out var phoneNumber, out var whatsAppId))
        {
            return;
        }

        var division = NormalizeDivision(input.Division);
        if (division is not null && !AvailableDivisions.Contains(division, StringComparer.Ordinal))
        {
            snackbar.Add("Pilih division yang tersedia dari Master Division.", Severity.Warning);
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            if (!await db.MasterRoles.AnyAsync(item => item.Roles == role))
            {
                snackbar.Add("Role tidak lagi tersedia. Pilih role terbaru dari Master Roles.", Severity.Warning);
                await LoadAsync();
                return;
            }

            if (await HasDuplicateContactAsync(db, phoneNumber, whatsAppId))
            {
                snackbar.Add("Nomor WhatsApp atau WA ID sudah digunakan PIC lain.", Severity.Warning);
                return;
            }

            db.MasterPics.Add(new MasterPic
            {
                Nama = nama,
                Role = role,
                PhoneNumber = phoneNumber,
                WhatsAppId = whatsAppId,
                Email = email,
                Division = division,
                Nickname = NormalizeNickname(input.Nickname)
            });
            await db.SaveChangesAsync();
            SearchText = string.Empty;
            snackbar.Add("PIC berhasil ditambahkan.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "menambahkan PIC", "PIC gagal disimpan. Periksa data dan coba lagi.");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    public async Task UpdateAsync(int id, MasterPicInput input)
    {
        var nama = input.Nama.Trim();
        var role = input.Role.Trim();
        if (string.IsNullOrWhiteSpace(nama))
        {
            snackbar.Add("Nama wajib diisi.", Severity.Warning);
            return;
        }
        if (nama.Length > 150)
        {
            snackbar.Add("Nama maksimal 150 karakter.", Severity.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(role))
        {
            snackbar.Add("Role wajib dipilih.", Severity.Warning);
            return;
        }
        if (!AvailableRoles.Contains(role, StringComparer.Ordinal))
        {
            snackbar.Add("Pilih role yang tersedia dari Master Roles.", Severity.Warning);
            return;
        }

        if (!TryNormalizeContacts(input, out var email, out var phoneNumber, out var whatsAppId))
        {
            return;
        }

        IsSaving = true;
        NotifyStateChanged();
        try
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            var pic = await db.MasterPics.SingleOrDefaultAsync(item => item.Id == id);
            if (pic is null)
            {
                snackbar.Add("PIC tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            if (!await db.MasterRoles.AnyAsync(item => item.Roles == role))
            {
                snackbar.Add("Role tidak lagi tersedia. Pilih role terbaru dari Master Roles.", Severity.Warning);
                await LoadAsync();
                return;
            }

            var division = NormalizeDivision(input.Division);
            if (division is not null && division != pic.Division &&
                !AvailableDivisions.Contains(division, StringComparer.Ordinal))
            {
                snackbar.Add("Pilih division yang tersedia dari Master Division.", Severity.Warning);
                return;
            }

            if (await HasDuplicateContactAsync(db, phoneNumber, whatsAppId, id))
            {
                snackbar.Add("Nomor WhatsApp atau WA ID sudah digunakan PIC lain.", Severity.Warning);
                return;
            }

            pic.Nama = nama;
            pic.Role = role;
            pic.PhoneNumber = phoneNumber;
            pic.WhatsAppId = whatsAppId;
            pic.Email = email;
            pic.Division = division;
            pic.Nickname = NormalizeNickname(input.Nickname);
            await db.SaveChangesAsync();
            snackbar.Add("Perubahan PIC berhasil disimpan.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "mengubah PIC", "Perubahan PIC gagal disimpan. Periksa data dan coba lagi.");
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
            var pic = await db.MasterPics.SingleOrDefaultAsync(item => item.Id == id);
            if (pic is null)
            {
                snackbar.Add("PIC tidak ditemukan. Daftar telah diperbarui.", Severity.Warning);
                await LoadAsync();
                return;
            }

            db.MasterPics.Remove(pic);
            await db.SaveChangesAsync();
            PendingDeleteId = null;
            snackbar.Add("PIC berhasil dihapus.", Severity.Success);
            await LoadAsync();
        }
        catch (Exception exception)
        {
            HandlePersistenceError(exception, "menghapus PIC", "PIC gagal dihapus. Coba lagi.");
        }
        finally
        {
            IsSaving = false;
            NotifyStateChanged();
        }
    }

    private void HandlePersistenceError(Exception exception, string operation, string fallbackMessage)
    {
        if (exception.GetBaseException() is SqlException)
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
            snackbar.Add(fallbackMessage, Severity.Error);
        }

        NotifyStateChanged();
    }

    private bool TryNormalizeContacts(
        MasterPicInput input,
        out string? email,
        out string? phoneNumber,
        out string? whatsAppId)
    {
        if (!MasterPicContact.TryNormalizeEmail(input.Email, out email))
        {
            phoneNumber = null;
            whatsAppId = null;
            snackbar.Add("Alamat email PIC tidak valid.", Severity.Warning);
            return false;
        }

        if (!MasterPicContact.TryNormalizePhoneNumber(input.PhoneNumber, out phoneNumber))
        {
            email = null;
            whatsAppId = null;
            snackbar.Add("Nomor WhatsApp harus berupa nomor internasional, contoh +6281234567890.", Severity.Warning);
            return false;
        }

        if (!MasterPicContact.TryNormalizeWhatsAppId(input.WhatsAppId, out whatsAppId))
        {
            email = null;
            snackbar.Add("WA ID harus berbentuk nomor@c.us, nomor@s.whatsapp.net, atau nomor@lid.", Severity.Warning);
            return false;
        }

        return true;
    }

    private static async Task<bool> HasDuplicateContactAsync(
        AppDbContext db,
        string? phoneNumber,
        string? whatsAppId,
        int? excludedPicId = null)
    {
        IQueryable<MasterPic> query = db.MasterPics;
        if (excludedPicId is { } id)
        {
            query = query.Where(pic => pic.Id != id);
        }

        return await query.AnyAsync(pic =>
            (phoneNumber != null && pic.PhoneNumber == phoneNumber) ||
            (whatsAppId != null && pic.WhatsAppId == whatsAppId));
    }

    private static string? NormalizeNickname(string? nickname)
    {
        var trimmed = nickname?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length > 100 ? trimmed[..100] : trimmed;
    }

    private static string? NormalizeDivision(string? division)
    {
        var trimmed = division?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length > 100 ? trimmed[..100] : trimmed;
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();
}

public sealed record MasterPicRow(
    int Id,
    int No,
    string Nama,
    string Role,
    string? PhoneNumber,
    string? WhatsAppId,
    string? Email,
    string? Division = null,
    string? Nickname = null);
