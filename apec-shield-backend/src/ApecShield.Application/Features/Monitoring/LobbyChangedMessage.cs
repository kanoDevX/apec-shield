namespace ApecShield.Application.Features.Monitoring;

/// <summary>A student joined (<c>Joined</c>) or was removed from a classroom session's lobby (F07).</summary>
public sealed record LobbyChangedMessage(Guid SessionId, Guid StudentId, string FullName, bool Joined);
