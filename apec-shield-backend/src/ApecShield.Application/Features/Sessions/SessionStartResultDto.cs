namespace ApecShield.Application.Features.Sessions;

/// <summary>Outcome of "Start for everyone": how many attempts started and who was skipped (with the reason code).</summary>
public sealed record SessionStartResultDto(ExamSessionDto Session, int Started, IReadOnlyList<SessionSkipDto> Skipped);
