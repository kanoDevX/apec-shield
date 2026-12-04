namespace ApecShield.Application.Features.Monitoring;

/// <summary>Snapshot for <c>GET /tests/{id}/live</c>; afterwards the monitor hub sends deltas.</summary>
public sealed record LiveTestDto(
    Guid TestId,
    string Title,
    DateTimeOffset ServerTime,
    int AssignedStudents,
    int NotStarted,
    int Finished,
    IReadOnlyList<LiveAttemptDto> Attempts);
