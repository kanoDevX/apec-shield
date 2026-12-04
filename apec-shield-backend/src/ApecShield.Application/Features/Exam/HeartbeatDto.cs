namespace ApecShield.Application.Features.Exam;

/// <summary>Client → hub every few seconds: page visibility, focus, full-screen state and current position.</summary>
public sealed record HeartbeatDto(bool Visible, bool Focused, bool Fullscreen, int? Position, DateTimeOffset? ClientTime);
