using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace PanoramicAdmin.Services;

/// <summary>
/// Membaca jadwal servis unit dari DB_SATUPAMA_PLT.dbo.plant_ps_predictive
/// (server terpisah dari RfidDb) lewat ConnectionStrings:PltDb di User Secrets.
/// </summary>
public sealed class PlantPredictiveService(
    IConfiguration configuration,
    IHostEnvironment environment)
{
    /// <summary>
    /// Plan servis terdekat (hari ini atau sesudahnya) per nomor unit, hanya untuk status >= 2.
    /// Kunci: equip_no huruf besar tanpa spasi tepi.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, DateTime>> GetNextPlansAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandTimeout = 30;
        command.CommandText = """
            SELECT UPPER(LTRIM(RTRIM(CONVERT(nvarchar(100), [equip_no])))) AS [EquipNo],
                   MIN([plan_start_date]) AS [NextPlan]
            FROM [dbo].[plant_ps_predictive]
            WHERE TRY_CONVERT(int, [status]) >= 2
              AND [plan_start_date] >= CONVERT(date, GETDATE())
              AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(100), [equip_no]))), N'') IS NOT NULL
            GROUP BY UPPER(LTRIM(RTRIM(CONVERT(nvarchar(100), [equip_no]))));
            """;

        var plans = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.IsDBNull(0) || reader.IsDBNull(1))
            {
                continue;
            }

            plans[Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? string.Empty] =
                reader.GetDateTime(1);
        }

        return plans;
    }

    private SqlConnection CreateConnection()
    {
        var connectionString = configuration.GetConnectionString("PltDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string PltDb belum dikonfigurasi.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (environment.IsDevelopment())
        {
            builder.TrustServerCertificate = true;
        }

        return new SqlConnection(builder.ConnectionString);
    }
}
