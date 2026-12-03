namespace ApecShield.Application.Features.Admin.Audit;

public sealed record AuditLogEntryDto(long Id, Guid? ActorId, string? ActorUserName, string Action, string EntityType,
    string? EntityId, DateTimeOffset At, string? DetailsJson);
