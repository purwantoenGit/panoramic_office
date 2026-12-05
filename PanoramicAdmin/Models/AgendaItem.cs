namespace PanoramicAdmin.Models;

public sealed record AgendaItem(
    int Id, DateOnly Date, string Organizer, TimeOnly Start, TimeOnly End, bool IsRoutine,
    string Name, string Audience, string Location);
