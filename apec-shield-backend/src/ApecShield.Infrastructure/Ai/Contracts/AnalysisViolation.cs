using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>An anti-cheat event (no client details); the offset is ms after the attempt started.</summary>
internal sealed record AnalysisViolation(ViolationType Type, long OffsetMs, int? DurationMs, ViolationAction Action);
