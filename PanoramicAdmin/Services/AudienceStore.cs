using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Master Agenda > Master Audience (lihat Database/Scripts/Create_MasterAudience.sql).</summary>
public sealed class AudienceStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<Audience>> ListAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.Audiences.AsNoTracking()
            .OrderBy(item => item.Name).ThenBy(item => item.Id)
            .ToListAsync();
    }

    /// <summary>Menambah (id = 0) atau memperbarui audience. Mengembalikan false bila nama dan asal sudah terdaftar.</summary>
    public async Task<bool> SaveAsync(int id, AudienceInput input)
    {
        var name = input.Name.Trim();
        var origin = input.Origin.Trim();

        await using var db = await dbContextFactory.CreateDbContextAsync();
        if (await db.Audiences.AnyAsync(item => item.Id != id && item.Name == name && item.Origin == origin))
        {
            return false;
        }

        if (id == 0)
        {
            db.Audiences.Add(new Audience { Name = name, Origin = origin });
        }
        else
        {
            var item = await db.Audiences.FindAsync(id);
            if (item is null) return true;
            item.Name = name;
            item.Origin = origin;
        }

        await db.SaveChangesAsync();
        return true;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.Audiences.Where(item => item.Id == id).ExecuteDeleteAsync();
    }
}
