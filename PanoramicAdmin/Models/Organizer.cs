namespace PanoramicAdmin.Models;

/// <summary>Organizer agenda beserta asalnya, mis. departemen atau perusahaan (tabel dbo.pano_master_organizer).</summary>
public sealed class Organizer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
}

public sealed record OrganizerInput(string Name, string Origin);
