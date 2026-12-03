namespace ApecShield.Application.Features.Admin.BulkImport;

/// <summary>Dry-run report. <see cref="ImportId"/> confirms the import within 10 minutes.</summary>
public sealed record BulkImportPreviewDto(Guid ImportId, int TotalRows, int ValidRows, IReadOnlyList<BulkImportRowDto> Rows,
    IReadOnlyList<string> NewGroups);
