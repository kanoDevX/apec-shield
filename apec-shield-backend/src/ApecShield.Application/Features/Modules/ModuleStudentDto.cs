namespace ApecShield.Application.Features.Modules;

public sealed record ModuleStudentDto(
    Guid StudentId,
    string FullName,
    string UserName,
    string? GroupName,
    DateTimeOffset AssignedAt,
    Guid? SourceGroupId,
    bool CanSignIn = true);
