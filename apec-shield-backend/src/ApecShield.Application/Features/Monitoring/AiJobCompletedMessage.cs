using ApecShield.Domain.Ai;

namespace ApecShield.Application.Features.Monitoring;

/// <summary>Monitor push to the requesting teacher when an AI job finished (completed or failed).</summary>
public sealed record AiJobCompletedMessage(Guid JobId, AiJobType Type, AiJobStatus Status, Guid? TestId);
