namespace ApecShield.Application.Features.Admin.Groups;

public sealed record GroupDetailsDto(GroupDto Group, IReadOnlyList<GroupMemberDto> Members);
