namespace PanoramicAdmin.ViewModels;

/// <summary>Isi gambar Project Issue yang akan dibagikan, mengikuti filter di halaman.</summary>
public sealed record ProjectIssueShareData(
    string Title,
    string? FilterInfo,
    int Open,
    int Progress,
    int Hold,
    int Late,
    IReadOnlyList<ProjectIssueShareIssue> Issues);

public sealed record ProjectIssueShareIssue(
    string Title,
    string? Project,
    string Due,
    string DueLabel,
    bool IsLate,
    int Done,
    int Total,
    IReadOnlyList<ProjectIssueSharePlan> Plans,
    // Dipakai tampilan Ringkas.
    string Kind,
    int? DaysLeft);

public sealed record ProjectIssueSharePlan(
    string Text,
    string Status,
    string Kind,
    string Pics,
    string? Feedback);
