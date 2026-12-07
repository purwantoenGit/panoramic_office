using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan agenda di tabel dbo.pano_agenda (lihat Database/Scripts/Create_Agenda.sql).</summary>
public sealed class AgendaStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<AgendaItem>> ForDateAsync(DateOnly date)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.Agenda.AsNoTracking()
            .Where(item => item.Date == date)
            .OrderBy(item => item.Start).ThenBy(item => item.End).ThenBy(item => item.Id)
            .ToListAsync();
    }

    /// <summary>Menambah agenda (Id = 0) atau memperbarui yang sudah ada.</summary>
    public async Task SaveAsync(AgendaItem item)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        if (item.Id == 0)
        {
            db.Agenda.Add(item);
        }
        else
        {
            var existing = await db.Agenda.FindAsync(item.Id);
            if (existing is null) return;
            db.Entry(existing).CurrentValues.SetValues(item);
        }

        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.Agenda.Where(item => item.Id == id).ExecuteDeleteAsync();
    }
}
