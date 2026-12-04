namespace ApecShield.Api.Hubs;

/// <summary>Server → student lobby messages of <c>/hubs/lobby</c> (F07).</summary>
public interface ILobbyClient
{
    Task SessionChanged(LobbySessionMessage message);

    /// <summary>The teacher removed the student from the lobby.</summary>
    Task Kicked(Guid sessionId);
}
