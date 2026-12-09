namespace ApecShield.Application.Features.Tests;

/// <summary>Completion of one test: students with a finished attempt / students with access, and flagged attempts.</summary>
public sealed record TestProgressDto(Guid TestId, int Submitted, int Assigned, int Flagged, int Active);
