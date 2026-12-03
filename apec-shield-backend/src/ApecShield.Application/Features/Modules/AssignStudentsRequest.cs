namespace ApecShield.Application.Features.Modules;

public sealed record AssignStudentsRequest(IReadOnlyList<Guid> StudentIds);
