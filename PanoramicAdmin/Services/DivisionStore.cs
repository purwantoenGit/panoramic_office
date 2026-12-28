using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Master Admin > Master Division (lihat Database/Scripts/Create_MasterDivision.sql).</summary>
public sealed class DivisionStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<Division>> ListAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.Divisions.AsNoTracking().OrderBy(item => item.Id).ToListAsync();
    }

    /// <summary>Menambah (id = 0) atau memperbarui division. Mengembalikan false bila nama sudah terdaftar.</summary>
    public async Task<bool> SaveAsync(int id, DivisionInput input)
    {
        var name = input.Name.Trim();

        await using var db = await dbContextFactory.CreateDbContextAsync();
        if (await db.Divisions.AnyAsync(item => item.Id != id && item.Name == name))
        {
            return false;
        }

        if (id == 0)
        {
            db.Divisions.Add(new Division { Name = name, IsActive = input.IsActive });
        }
        else
        {
            var item = await db.Divisions.FindAsync(id);
            if (item is null) return true;
            item.Name = name;
            item.IsActive = input.IsActive;
        }

        await db.SaveChangesAsync();
        return true;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.Divisions.Where(item => item.Id == id).ExecuteDeleteAsync();
    }
}
