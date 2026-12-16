namespace PanoramicAdmin.Models;

/// <summary>Audience agenda beserta asalnya, mis. departemen atau perusahaan (tabel dbo.pano_master_audience).</summary>
public sealed class Audience
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
}

public sealed record AudienceInput(string Name, string Origin);
