using ApecShield.Domain.Modules;

namespace ApecShield.Application.Features.Modules;

/// <summary>
/// A module with summary counts. <see cref="RowVersion"/> (base64) is echoed back on update. <see cref="MyRole"/> is the
/// caller's role (owner or collaborator role, F15).
/// </summary>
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
    string RowVersion,
    Guid SemesterId,
    string SemesterName,
    ModuleRole MyRole,
    Guid? GradingScaleId);
