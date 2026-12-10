namespace ApecShield.Application.Features.Sessions;

/// <summary>Optional body of <c>POST …/sessions/{id}/pause</c>: a short note for the students (e.g. "Fire drill").</summary>
public sealed record PauseSessionRequest(string? Reason);
