namespace ApecShield.Application.Features.Sessions;

/// <summary>The room PIN to show on the projector; it changes every <c>StepSeconds</c>.</summary>
public sealed record SessionPinDto(string Pin, DateTimeOffset ValidUntil, int StepSeconds);
