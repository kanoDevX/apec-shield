namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>One parsed data row of a student import file (1-based row number including the header).</summary>
internal sealed record StudentRow(int RowNumber, string FullName, string? GroupName, string? PreferredLanguage);
