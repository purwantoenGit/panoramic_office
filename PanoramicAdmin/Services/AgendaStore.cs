using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>
/// Penyimpanan agenda: agenda tunggal di dbo.pano_agenda, agenda berulang di dbo.pano_agenda_series
/// dan dbo.pano_agenda_exception (lihat Database/Scripts/Create_Agenda.sql dan Create_AgendaSeries.sql).
/// Kejadian agenda berulang dihitung saat dibaca.
/// </summary>
public sealed class AgendaStore(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public Task<IReadOnlyList<AgendaItem>> ForDateAsync(DateOnly date) => ForRangeAsync(date, date);

    /// <summary>Semua agenda (tunggal dan kejadian berulang) pada rentang tanggal, urut waktu.</summary>
    public async Task<IReadOnlyList<AgendaItem>> ForRangeAsync(DateOnly from, DateOnly to)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var items = await db.Agenda.AsNoTracking()
            .Where(item => item.Date >= from && item.Date <= to)
            .ToListAsync();

        var series = await db.AgendaSeries.AsNoTracking().Where(s => s.StartDate <= to).ToListAsync();
        if (series.Count > 0)
        {
            var ids = series.Select(s => s.Id).ToList();
            var exceptions = await db.AgendaExceptions.AsNoTracking()
                .Where(e => ids.Contains(e.SeriesId) &&
                    ((e.OriginalDate >= from && e.OriginalDate <= to) || (e.NewDate >= from && e.NewDate <= to)))
                .ToListAsync();
            var overridden = exceptions.Select(e => (e.SeriesId, e.OriginalDate)).ToHashSet();

            foreach (var s in series.Where(s => s.EndType != RecurrenceEnd.Date || s.EndDate >= from))
            {
                foreach (var date in AgendaRecurrence.Dates(s.StartDate, s.Rule, from, to))
                {
                    if (!overridden.Contains((s.Id, date))) items.Add(Occurrence(s, date, date));
                }
            }

            foreach (var e in exceptions.Where(e => !e.IsDeleted && e.NewDate >= from && e.NewDate <= to))
            {
                var s = series.First(candidate => candidate.Id == e.SeriesId);
                items.Add(new AgendaItem(
                    0, e.NewDate ?? e.OriginalDate, e.Organizer ?? s.Organizer, e.Start ?? s.Start, e.End ?? s.End,
                    e.IsRoutine ?? s.IsRoutine, e.Name ?? s.Name, e.Audience ?? s.Audience, e.Location ?? s.Location)
                {
                    SeriesId = s.Id,
                    OriginalDate = e.OriginalDate,
                    Rule = s.Rule
                });
            }
        }

        return items.OrderBy(item => item.Date).ThenBy(item => item.Start).ThenBy(item => item.End)
            .ThenBy(item => item.Id).ToList();
    }

    /// <summary>
    /// Menyimpan agenda. <paramref name="rule"/> adalah aturan ulang dari dialog (null = tidak berulang);
    /// <paramref name="scope"/> hanya berlaku untuk kejadian dari agenda berulang.
    /// </summary>
    public Task SaveAsync(AgendaItem item, RecurrenceRule? rule = null, AgendaScope scope = AgendaScope.All) =>
        InTransactionAsync(db => ApplySaveAsync(db, item, rule, scope));

    public Task DeleteAsync(AgendaItem item, AgendaScope scope = AgendaScope.All) =>
        InTransactionAsync(db => ApplyDeleteAsync(db, item, scope));

    /// <summary>
    /// Menjalankan perubahan dalam satu transaksi lewat execution strategy (retry SQL Server tidak mengizinkan
    /// transaksi manual di luarnya). Konteks dibuat baru di tiap percobaan agar state tidak tertinggal.
    /// </summary>
    private async Task InTransactionAsync(Func<AppDbContext, Task> work)
    {
        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await work(db);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    private static async Task ApplySaveAsync(AppDbContext db, AgendaItem item, RecurrenceRule? rule, AgendaScope scope)
    {
        if (item.SeriesId is null)
        {
            if (rule is null)
            {
                await SaveSingleAsync(db, item);
            }
            else
            {
                if (item.Id != 0) await db.Agenda.Where(a => a.Id == item.Id).ExecuteDeleteAsync();
                db.AgendaSeries.Add(NewSeries(item, rule));
            }
        }
        else if (await db.AgendaSeries.FindAsync(item.SeriesId) is { } series)
        {
            var original = item.OriginalDate ?? item.Date;
            if (scope == AgendaScope.Following && original <= series.StartDate) scope = AgendaScope.All;

            switch (scope)
            {
                case AgendaScope.This:
                    await UpsertExceptionAsync(db, series, original, item);
                    break;

                case AgendaScope.Following:
                    await EndSeriesBeforeAsync(db, series, original);
                    AddSeriesOrSingle(db, item, rule);
                    break;

                default:
                    if (rule is null)
                    {
                        await DeleteSeriesAsync(db, series);
                        AddSeriesOrSingle(db, item, null);
                    }
                    else
                    {
                        CopyTemplate(series, item);
                        series.Rule = rule;
                        if (item.Date != original) series.StartDate = series.StartDate.AddDays(item.Date.DayNumber - original.DayNumber);
                    }

                    break;
            }
        }
    }

    private static async Task ApplyDeleteAsync(AppDbContext db, AgendaItem item, AgendaScope scope)
    {
        if (item.SeriesId is null)
        {
            await db.Agenda.Where(a => a.Id == item.Id).ExecuteDeleteAsync();
        }
        else if (await db.AgendaSeries.FindAsync(item.SeriesId) is { } series)
        {
            var original = item.OriginalDate ?? item.Date;
            if (scope == AgendaScope.Following && original <= series.StartDate) scope = AgendaScope.All;

            switch (scope)
            {
                case AgendaScope.This:
                    var existing = await db.AgendaExceptions
                        .FirstOrDefaultAsync(e => e.SeriesId == series.Id && e.OriginalDate == original);
                    if (existing is null)
                    {
                        db.AgendaExceptions.Add(new AgendaException
                        {
                            SeriesId = series.Id,
                            OriginalDate = original,
                            IsDeleted = true
                        });
                    }
                    else
                    {
                        ResetException(existing, isDeleted: true);
                    }

                    break;

                case AgendaScope.Following:
                    await EndSeriesBeforeAsync(db, series, original);
                    break;

                default:
                    await DeleteSeriesAsync(db, series);
                    break;
            }
        }
    }

    private static AgendaItem Occurrence(AgendaSeries s, DateOnly date, DateOnly original) => new(
        0, date, s.Organizer, s.Start, s.End, s.IsRoutine, s.Name, s.Audience, s.Location)
    {
        SeriesId = s.Id,
        OriginalDate = original,
        Rule = s.Rule
    };

    private static async Task SaveSingleAsync(AppDbContext db, AgendaItem item)
    {
        if (item.Id == 0)
        {
            db.Agenda.Add(item);
            return;
        }

        var existing = await db.Agenda.FindAsync(item.Id);
        if (existing is not null) db.Entry(existing).CurrentValues.SetValues(item);
    }

    private static AgendaSeries NewSeries(AgendaItem item, RecurrenceRule rule)
    {
        var series = new AgendaSeries { StartDate = item.Date, Rule = rule };
        CopyTemplate(series, item);
        return series;
    }

    private static void CopyTemplate(AgendaSeries series, AgendaItem item)
    {
        series.Organizer = item.Organizer;
        series.Start = item.Start;
        series.End = item.End;
        series.IsRoutine = item.IsRoutine;
        series.Name = item.Name;
        series.Audience = item.Audience;
        series.Location = item.Location;
    }

    private static void AddSeriesOrSingle(AppDbContext db, AgendaItem item, RecurrenceRule? rule)
    {
        if (rule is null)
        {
            db.Agenda.Add(item with { Id = 0, SeriesId = null, OriginalDate = null, Rule = null });
        }
        else
        {
            db.AgendaSeries.Add(NewSeries(item, rule));
        }
    }

    /// <summary>Menghentikan seri sehari sebelum <paramref name="splitDate"/> dan membuang pengecualian sesudahnya.</summary>
    private static async Task EndSeriesBeforeAsync(AppDbContext db, AgendaSeries series, DateOnly splitDate)
    {
        series.EndType = RecurrenceEnd.Date;
        series.EndDate = splitDate.AddDays(-1);
        series.OccurrenceCount = null;
        await db.AgendaExceptions
            .Where(e => e.SeriesId == series.Id && e.OriginalDate >= splitDate)
            .ExecuteDeleteAsync();
    }

    private static async Task DeleteSeriesAsync(AppDbContext db, AgendaSeries series)
    {
        await db.AgendaExceptions.Where(e => e.SeriesId == series.Id).ExecuteDeleteAsync();
        db.AgendaSeries.Remove(series);
    }

    private static async Task UpsertExceptionAsync(AppDbContext db, AgendaSeries series, DateOnly original, AgendaItem item)
    {
        var exception = await db.AgendaExceptions
            .FirstOrDefaultAsync(e => e.SeriesId == series.Id && e.OriginalDate == original);
        if (exception is null)
        {
            exception = new AgendaException { SeriesId = series.Id, OriginalDate = original };
            db.AgendaExceptions.Add(exception);
        }

        ResetException(exception, isDeleted: false);
        exception.NewDate = item.Date;
        exception.Organizer = item.Organizer;
        exception.Start = item.Start;
        exception.End = item.End;
        exception.IsRoutine = item.IsRoutine;
        exception.Name = item.Name;
        exception.Audience = item.Audience;
        exception.Location = item.Location;
    }

    private static void ResetException(AgendaException exception, bool isDeleted)
    {
        exception.IsDeleted = isDeleted;
        exception.NewDate = null;
        exception.Organizer = null;
        exception.Start = null;
        exception.End = null;
        exception.IsRoutine = null;
        exception.Name = null;
        exception.Audience = null;
        exception.Location = null;
    }
}
