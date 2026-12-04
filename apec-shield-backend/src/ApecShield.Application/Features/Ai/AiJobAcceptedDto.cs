namespace ApecShield.Application.Features.Ai;

/// <summary>Body of a <c>202 Accepted</c> AI request; poll <c>GET /ai/jobs/{jobId}</c> or wait for <c>AiJobCompleted</c>.</summary>
public sealed record AiJobAcceptedDto(Guid JobId);
