using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Penyimpanan Master Agenda > Lokasi Meeting (lihat Database/Scripts/Create_MasterMeetingRoom.sql).</summary>
public sealed class MeetingRoomStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<MeetingRoom>> ListAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.MeetingRooms.AsNoTracking()
            .OrderBy(room => room.Name).ThenBy(room => room.Id)
            .ToListAsync();
    }

    /// <summary>Menambah (id = 0) atau memperbarui ruang. Mengembalikan false bila nama dan lokasi sudah terdaftar.</summary>
    public async Task<bool> SaveAsync(int id, MeetingRoomInput input)
    {
        var name = input.Name.Trim();
        var location = input.Location.Trim();

        await using var db = await dbContextFactory.CreateDbContextAsync();
        if (await db.MeetingRooms.AnyAsync(room => room.Id != id && room.Name == name && room.Location == location))
        {
            return false;
        }

        if (id == 0)
        {
            db.MeetingRooms.Add(new MeetingRoom { Name = name, Location = location });
        }
        else
        {
            var room = await db.MeetingRooms.FindAsync(id);
            if (room is null) return true;
            room.Name = name;
            room.Location = location;
        }

        await db.SaveChangesAsync();
        return true;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        await db.MeetingRooms.Where(room => room.Id == id).ExecuteDeleteAsync();
    }
}
