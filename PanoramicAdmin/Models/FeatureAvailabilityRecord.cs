namespace PanoramicAdmin.Models;

public sealed class FeatureAvailabilityRecord
{
    public string Site { get; set; } = string.Empty;
    public string Item { get; set; } = string.Empty;
    public string Project { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public int WeekInYear { get; set; }
    public int WeekInMonth { get; set; }
    public string Month { get; set; } = string.Empty;
    public string? TypeMonth { get; set; }
    public string? Unit { get; set; }
    public double? Target { get; set; }
    public double? Actual { get; set; }
    public byte? Hig { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
