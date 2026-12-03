namespace ApecShield.Application.Features.Modules;

/// <summary>A module with summary counts. <see cref="RowVersion"/> (base64) is echoed back on update.</summary>
public sealed record ModuleDto(
    Guid Id,
    string SubjectName,
    string Code,
    string? Description,
    bool IsArchived,
    int TestCount,
    int StudentCount,
    int ActiveAttemptCount,
    DateTimeOffset CreatedAt,
    string RowVersion);
