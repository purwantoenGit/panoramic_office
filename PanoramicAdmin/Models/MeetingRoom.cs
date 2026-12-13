namespace PanoramicAdmin.Models;

/// <summary>Ruang meeting beserta lokasinya (tabel dbo.pano_master_meeting_room).</summary>
public sealed class MeetingRoom
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
}

public sealed record MeetingRoomInput(string Name, string Location);
