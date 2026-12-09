namespace ApecShield.Application.Features.Admin.Modules;

/// <summary>A module as the admin sees it (read-only list for ownership transfer).</summary>
public sealed record AdminModuleDto(
    Guid Id,
    string SubjectName,
    string Code,
    bool IsArchived,
    Guid OwnerTeacherId,
    string OwnerFullName,
    string OwnerUserName,
    string SemesterName,
    DateTimeOffset CreatedAt);
