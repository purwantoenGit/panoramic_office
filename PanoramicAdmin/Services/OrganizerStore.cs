using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Master Agenda > Master Organizer (lihat Database/Scripts/Create_MasterOrganizer.sql).</summary>
public sealed class OrganizerStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<Organizer>> ListAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.Organizers.AsNoTracking()
            .OrderBy(item => item.Name).ThenBy(item => item.Id)
            .ToListAsync();
    }

    /// <summary>Menambah (id = 0) atau memperbarui organizer. Mengembalikan false bila nama dan asal sudah terdaftar.</summary>
    public async Task<bool> SaveAsync(int id, OrganizerInput input)
    {
        var name = input.Name.Trim();
        var origin = input.Origin.Trim();

        await using var db = await dbContextFactory.CreateDbContextAsync();
        if (await db.Organizers.AnyAsync(item => item.Id != id && item.Name == name && item.Origin == origin))
        {
            return false;
        }

        if (id == 0)
        {
            db.Organizers.Add(new Organizer { Name = name, Origin = origin });
        }
        else
        {
            var item = await db.Organizers.FindAsync(id);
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
        await db.Organizers.Where(item => item.Id == id).ExecuteDeleteAsync();
    }
}
