namespace ApecShield.Application.Features.Admin.Groups;

public sealed record GroupDto(Guid Id, string Name, int AdmissionYear, bool IsArchived, int MemberCount);
