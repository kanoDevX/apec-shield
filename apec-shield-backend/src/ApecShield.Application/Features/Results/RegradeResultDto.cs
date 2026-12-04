namespace ApecShield.Application.Features.Results;

/// <summary>Outcome of <c>POST /tests/{id}/regrade</c>.</summary>
public sealed record RegradeResultDto(int Regraded, int ScoreChanged);
