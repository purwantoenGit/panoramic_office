namespace PanoramicAdmin.Models;

public enum MetricStatus { NoData, Good, Warning, Bad }

/// <summary>Batas warna: hijau di atas <see cref="GreenAbove"/>, merah di bawah <see cref="RedBelow"/>.</summary>
public sealed record MetricDefinition(string Name, double GreenAbove, double RedBelow, bool GreenInclusive = false)
{
    public static readonly MetricDefinition[] All =
    [
        new("Feature Availability", 90, 85),
        new("Hardware Availability", 95, 90),
        new("Digital Compliance", 90, 85),
        // Follow Up Index hijau hanya jika tepat 100%.
        new("Follow Up Index", 100, 95, GreenInclusive: true)
    ];

    public MetricStatus StatusOf(double? value) => value switch
    {
        null => MetricStatus.NoData,
        { } v when v < RedBelow => MetricStatus.Bad,
        { } v when v > GreenAbove || (GreenInclusive && v >= GreenAbove) => MetricStatus.Good,
        _ => MetricStatus.Warning
    };
}
