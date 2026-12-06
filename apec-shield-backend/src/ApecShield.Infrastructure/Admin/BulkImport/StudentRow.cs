namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>One parsed data row of a student import file (1-based row number including the header).</summary>
/// <summary><see cref="IsMinor"/> is <see langword="null"/> when the IsMinor cell could not be read.</summary>
internal sealed record StudentRow(int RowNumber, string FullName, string? GroupName, string? PreferredLanguage, bool? IsMinor = false);
