using ApecShield.Domain.Ai;

namespace ApecShield.Application.Features.Ai;

/// <summary>What a callback did: <see cref="Changed"/> is <c>false</c> for a repeated (idempotent) delivery.</summary>
public sealed record AiCallbackOutcome(Guid JobId, AiJobStatus Status, bool Changed);
