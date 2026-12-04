using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Exam;

/// <summary>What the server did with a reported event.</summary>
public sealed record ViolationOutcomeDto(ViolationAction Action, AttemptStatus Status, int WarningsLeft);
