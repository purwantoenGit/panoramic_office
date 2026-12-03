namespace PanoramicAdmin.Models;

public sealed class DivisionKpiIndicator
{
    public int Id { get; set; }
    public int Year { get; set; }
    public string Perspective { get; set; } = string.Empty;
    public string Indicator { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public string SemesterTarget { get; set; } = string.Empty;
    public string YearTarget { get; set; } = string.Empty;
    public string Formula { get; set; } = string.Empty;
}

public sealed class DivisionKpiInput
{
    public int Year { get; set; }
    public string Perspective { get; set; } = string.Empty;
    public string Indicator { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public string SemesterTarget { get; set; } = string.Empty;
    public string YearTarget { get; set; } = string.Empty;
    public string Formula { get; set; } = string.Empty;
}
