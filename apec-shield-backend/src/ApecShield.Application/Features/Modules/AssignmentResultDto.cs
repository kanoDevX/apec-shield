namespace ApecShield.Application.Features.Modules;

/// <summary>Students actually added (already assigned ones are skipped silently).</summary>
public sealed record AssignmentResultDto(int Added, int AlreadyAssigned);
