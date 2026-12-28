namespace PanoramicAdmin.Models;

/// <summary>Master division (tabel dbo.pano_master_division).</summary>
public sealed class Division
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed record DivisionInput(string Name, bool IsActive);
