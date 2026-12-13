namespace PanoramicAdmin.Models;

/// <summary>
/// Satu agenda pada satu tanggal. Agenda tunggal disimpan di dbo.pano_agenda; kejadian dari agenda berulang
/// dihitung dari <see cref="AgendaSeries"/> sehingga properti seri di bawah tidak disimpan di tabel.
/// </summary>
public sealed record AgendaItem(
    int Id, DateOnly Date, string Organizer, TimeOnly Start, TimeOnly End, bool IsRoutine,
    string Name, string Audience, string Location)
{
    /// <summary>Id seri bila agenda ini bagian dari agenda berulang.</summary>
    public int? SeriesId { get; init; }

    /// <summary>Tanggal asli kejadian di dalam seri (berbeda dari <see cref="Date"/> bila kejadian dipindah).</summary>
    public DateOnly? OriginalDate { get; init; }

    /// <summary>Aturan ulang seri; null untuk agenda tunggal.</summary>
    public RecurrenceRule? Rule { get; init; }

    public bool IsRecurring => SeriesId is not null;

    /// <summary>Kunci unik untuk daftar tampilan.</summary>
    public string Key => SeriesId is null ? $"s{Id}" : $"r{SeriesId}-{OriginalDate:yyyyMMdd}";
}

public sealed record AgendaDialogResult(AgendaItem Item, RecurrenceRule? Rule);
