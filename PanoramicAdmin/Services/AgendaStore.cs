using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>
/// Penyimpanan agenda sementara di memori: data hilang saat aplikasi dimulai ulang.
/// Ganti dengan tabel database saat sudah tersedia. Data contoh hanya diisi pada Development.
/// </summary>
public sealed class AgendaStore
{
    private readonly object _gate = new();
    private readonly List<AgendaItem> _items = [];
    private int _lastId;

    public AgendaStore(IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment()) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        Seed(today, "Operasional", 7, 0, 9, 0, true, "Daily Briefing Operasional (contoh)", "All Dept Head", "Ruang Meeting Utama");
        Seed(today, "Tim Digital", 9, 30, 10, 30, false, "Review Smart Refueling (contoh)", "Tim Digital, Plant", "Online");
        Seed(today, "Document Control", 13, 0, 14, 0, false, "Evaluasi SOP (contoh)", "Document Control", "Ruang Training");
        Seed(today, "Scrum Master", 15, 30, 17, 0, true, "Sprint Planning (contoh)", "Scrum Team", "War Room");
    }

    public IReadOnlyList<AgendaItem> ForDate(DateOnly date)
    {
        lock (_gate)
        {
            return _items.Where(item => item.Date == date)
                .OrderBy(item => item.Start).ThenBy(item => item.End).ToArray();
        }
    }

    /// <summary>Menambah agenda (Id = 0) atau memperbarui yang sudah ada.</summary>
    public void Save(AgendaItem item)
    {
        lock (_gate)
        {
            if (item.Id == 0)
            {
                _items.Add(item with { Id = ++_lastId });
                return;
            }

            var index = _items.FindIndex(existing => existing.Id == item.Id);
            if (index >= 0) _items[index] = item;
        }
    }

    public void Delete(int id)
    {
        lock (_gate) _items.RemoveAll(item => item.Id == id);
    }

    private void Seed(DateOnly date, string organizer, int startHour, int startMinute, int endHour, int endMinute,
        bool isRoutine, string name, string audience, string location) =>
        Save(new AgendaItem(0, date, organizer, new(startHour, startMinute), new(endHour, endMinute),
            isRoutine, name, audience, location));
}
