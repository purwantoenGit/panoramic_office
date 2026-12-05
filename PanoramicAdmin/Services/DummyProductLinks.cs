using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>
/// Tautan Main Dashboard: tiga per produk. Tautan contoh hanya tampil pada environment Development;
/// halaman internal yang sudah ada tampil di semua environment.
/// Ganti dengan data dari tabel admin saat sudah tersedia.
/// </summary>
public static class DummyProductLinks
{
    private static readonly Dictionary<string, ProductLink> InternalPages = new()
    {
        ["OMP"] = new("Sprint Monitoring", "Pemantauan sprint OMP", "/omp-scrum-project"),
        ["IMMOCS"] = new("Device Management", "Pengelolaan perangkat IMMOCS", "/immocs/device-management")
    };

    public static IReadOnlyList<ProductLink> For(string product, bool includeSamples)
    {
        var links = new List<ProductLink>();
        if (InternalPages.TryGetValue(product, out var page)) links.Add(page);
        if (!includeSamples) return links;

        ProductLink[] samples =
        [
            Sample(product, "Dashboard Utama", "Ringkasan performa produk"),
            Sample(product, "Dashboard Monitoring", "Status unit dan perangkat"),
            Sample(product, "Dashboard Laporan", "Rekap dan tren periode berjalan")
        ];
        links.AddRange(samples.Take(3 - links.Count));
        return links;
    }

    private static ProductLink Sample(string product, string title, string description) => new(
        title, $"{description} (contoh)",
        $"/contoh-dashboard.html?produk={Uri.EscapeDataString(product)}&menu={Uri.EscapeDataString(title)}");
}
