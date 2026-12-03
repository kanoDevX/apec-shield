namespace ApecShield.Application.Features.Admin.Groups;

public sealed record GroupMembersRequest(IReadOnlyList<Guid> StudentIds);
