namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>POST /v1/jobs/essay-assist</c> (F24): the question, its rubric and pseudonymised, scrubbed essays.</summary>
internal sealed record EssayAssistRequest(
    Guid JobId,
    string Language,
    string Question,
    string? Rubric,
    decimal MaxPoints,
    IReadOnlyList<EssayItem> Essays);
