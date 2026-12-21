using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>
/// Mengambil status servis berdasarkan RFID dari workflow n8n "WA - Status Servis" (webhook yang sama
/// dengan bot WhatsApp). Aplikasi tidak membaca database RFID langsung; token webhook hanya ada di server.
/// </summary>
public sealed class RfidStatusServisService(HttpClient httpClient, IConfiguration configuration, IMemoryCache cache)
{
    /// <summary>Query RFID di n8n bisa makan puluhan detik; hasilnya disimpan sebentar agar pemuatan ulang cepat.</summary>
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(3);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <param name="forceRefresh">Lewati cache dan ambil data terbaru dari n8n.</param>
    public async Task<RfidStatusServisView> GetAsync(
        string district,
        DateOnly date,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var key = $"rfid-status-servis:{district}:{date:yyyy-MM-dd}";
        if (!forceRefresh && cache.TryGetValue(key, out RfidStatusServisView? cached) && cached is not null)
        {
            return cached;
        }

        var view = await FetchAsync(district, date, cancellationToken);
        cache.Set(key, view, CacheDuration);
        return view;
    }

    private async Task<RfidStatusServisView> FetchAsync(string district, DateOnly date, CancellationToken cancellationToken)
    {
        var webhookUrl = configuration["N8n:StatusServisWebhookUrl"];
        if (!Uri.TryCreate(webhookUrl, UriKind.Absolute, out var webhookUri) ||
            (webhookUri.Scheme != Uri.UriSchemeHttp && webhookUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                "N8n:StatusServisWebhookUrl belum diisi dengan URL http/https yang valid (lihat .env.example).");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, webhookUri)
        {
            Content = JsonContent.Create(new
            {
                command = "!servis",
                district,
                date = date.ToString("yyyy-MM-dd"),
                source = "panoramic-admin"
            })
        };

        var token = configuration["N8n:WebhookToken"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.TryAddWithoutValidation("X-N8N-Webhook-Token", token);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(DescribeFailure(response.StatusCode), null, response.StatusCode);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidOperationException(
                "n8n membalas HTTP 200 tetapi isinya kosong. Buka tab Executions di n8n dan periksa node " +
                "\"Build Response\" dan \"Respond to Webhook\" pada eksekusi terakhir.");
        }

        RfidStatusServisResponse? result;
        try
        {
            result = JsonSerializer.Deserialize<RfidStatusServisResponse>(body, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Balasan n8n bukan JSON status servis yang valid ({ex.Message}). Periksa node Respond to Webhook.", ex);
        }

        return RfidStatusServisView.Build(district, date,
            result ?? throw new InvalidOperationException("n8n mengembalikan balasan kosong."));
    }

    private static string DescribeFailure(System.Net.HttpStatusCode status) => (int)status switch
    {
        401 or 403 => "Ditolak n8n (HTTP 403): token webhook tidak cocok.",
        404 => "Webhook n8n tidak ditemukan (HTTP 404): workflow belum aktif atau URL salah.",
        >= 500 => $"Workflow n8n error (HTTP {(int)status}). Lihat tab Executions di n8n.",
        _ => $"n8n mengembalikan HTTP {(int)status}."
    };
}
