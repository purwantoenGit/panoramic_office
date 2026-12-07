namespace PanoramicAdmin.Services;

/// <summary>
/// DATA CONTOH untuk mendesain Main Dashboard. Hanya ditampilkan pada environment Development.
/// Ganti dengan query YTD dari database saat sumber data sudah tersedia.
/// </summary>
public static class DummyProductMetrics
{
    // Urutan nilai mengikuti MetricDefinition.All; null berarti belum ada data.
    private static readonly Dictionary<string, double?[]> Values = new()
    {
        ["OPA"] = [96.4, 97.1, 93.8, 100],
        ["MH02"] = [92.7, 93.5, 91.2, 98.0],
        ["OBSMS"] = [88.3, 96.2, 86.9, 96.4],
        ["MIR"] = [83.5, 91.8, 88.1, 92.0],
        ["CAS"] = [94.1, 88.6, 95.0, 100],
        ["TRANSMAN"] = [97.8, 98.4, 96.3, 100],
        ["IFLASH"] = [91.5, 94.2, 84.2, 97.5],
        ["H2D"] = [86.9, 89.3, 89.4, 94.1],
        ["REMOTE DOZER"] = [93.2, 95.8, 92.6, 99.0],
        ["OMP"] = [95.6, 96.9, 94.7, 100],
        ["IMMOCS"] = [89.1, 92.4, 90.8, 95.5],
        ["D.TWIN"] = [84.2, 90.7, 82.5, 90.3],
        ["CCTV"] = [98.1, 99.2, 97.4, 100],
        ["COMPVISION"] = [90.6, 95.3, null, null]
    };

    public static double?[] For(string product) =>
        Values.TryGetValue(product, out var values) ? values : new double?[4];
}
