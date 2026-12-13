using MudBlazor;
using PanoramicAdmin.Components.Dialogs;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

/// <summary>Alur tambah, edit, dan hapus agenda (dialog + simpan) yang dipakai Daily Agenda dan Calendar.</summary>
public sealed class AgendaEditor(AgendaStore store, IDialogService dialogs, ISnackbar snackbar)
{
    private static readonly DialogOptions FormOptions = new() { MaxWidth = MaxWidth.Small, FullWidth = true };
    private static readonly DialogOptions ScopeOptions = new() { MaxWidth = MaxWidth.ExtraSmall, FullWidth = true };

    /// <summary>Mengembalikan tanggal agenda yang disimpan, atau null bila dibatalkan atau gagal.</summary>
    public Task<DateOnly?> AddAsync(DateOnly date) => FormAsync(
        new AgendaItem(0, date, string.Empty, new(7, 0), new(9, 0), false, string.Empty, string.Empty, string.Empty),
        AgendaScope.All);

    public async Task<DateOnly?> EditAsync(AgendaItem item)
    {
        var scope = AgendaScope.All;
        if (item.IsRecurring)
        {
            if (await AskScopeAsync("Edit agenda berulang", item) is not { } chosen) return null;
            scope = chosen;
        }

        return await FormAsync(item, scope);
    }

    /// <summary>Mengembalikan true bila agenda dihapus.</summary>
    public async Task<bool> DeleteAsync(AgendaItem item)
    {
        var scope = AgendaScope.All;
        if (item.IsRecurring)
        {
            if (await AskScopeAsync("Hapus agenda berulang", item) is not { } chosen) return false;
            scope = chosen;
        }
        else if (await dialogs.ShowMessageBoxAsync(
            "Hapus agenda", $"Hapus \"{item.Name}\"?", yesText: "Hapus", cancelText: "Batal") != true)
        {
            return false;
        }

        try
        {
            await store.DeleteAsync(item, scope);
            snackbar.Add("Agenda dihapus.", Severity.Success);
            return true;
        }
        catch (Exception)
        {
            snackbar.Add("Agenda gagal dihapus.", Severity.Error);
            return false;
        }
    }

    private async Task<AgendaScope?> AskScopeAsync(string title, AgendaItem item)
    {
        var parameters = new DialogParameters<AgendaScopeDialog>
        {
            { dialog => dialog.Title, title },
            { dialog => dialog.AgendaName, item.Name }
        };
        var reference = await dialogs.ShowAsync<AgendaScopeDialog>(string.Empty, parameters, ScopeOptions);
        var result = await reference.Result;
        return result is { Canceled: false, Data: AgendaScope scope } ? scope : null;
    }

    private async Task<DateOnly?> FormAsync(AgendaItem item, AgendaScope scope)
    {
        var parameters = new DialogParameters<AgendaDialog>
        {
            { dialog => dialog.Item, item },
            { dialog => dialog.Scope, scope }
        };
        var reference = await dialogs.ShowAsync<AgendaDialog>(string.Empty, parameters, FormOptions);
        var result = await reference.Result;
        if (result is not { Canceled: false, Data: AgendaDialogResult saved }) return null;

        try
        {
            await store.SaveAsync(saved.Item, saved.Rule, scope);
            snackbar.Add("Agenda disimpan.", Severity.Success);
            return saved.Item.Date;
        }
        catch (Exception)
        {
            snackbar.Add("Agenda gagal disimpan.", Severity.Error);
            return null;
        }
    }
}
