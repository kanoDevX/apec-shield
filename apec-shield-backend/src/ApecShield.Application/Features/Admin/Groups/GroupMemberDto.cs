namespace ApecShield.Application.Features.Admin.Groups;

public sealed record GroupMemberDto(Guid StudentId, string UserName, string FullName);
