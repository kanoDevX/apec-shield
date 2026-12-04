namespace ApecShield.Application.Features.Sessions;

/// <summary>A lobby participant "Start for everyone" did not start, e.g. <c>NO_ATTEMPTS_LEFT</c>.</summary>
public sealed record SessionSkipDto(Guid StudentId, string Code);
