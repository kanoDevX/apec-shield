namespace ApecShield.Application.Features.Admin.BulkImport;

public sealed record BulkImportRowDto(int RowNumber, string FullName, string? GroupName, string PreferredLanguage,
    string SuggestedUserName, IReadOnlyList<string> Errors, bool IsMinor = false);
