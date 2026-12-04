using ApecShield.Domain.Sessions;

namespace ApecShield.Api.Hubs;

/// <summary>The session changed: once <c>Running</c> the lobby page calls the start endpoint.</summary>
public sealed record LobbySessionMessage(Guid SessionId, ExamSessionStatus Status, bool IsPaused);
