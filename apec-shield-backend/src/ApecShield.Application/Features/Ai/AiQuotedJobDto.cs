namespace ApecShield.Application.Features.Ai;

/// <summary>A queued job and the quota units it uses.</summary>
public sealed record AiQuotedJobDto(Guid JobId, int QuotaUnits);
