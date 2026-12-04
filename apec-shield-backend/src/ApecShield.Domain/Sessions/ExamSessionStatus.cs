namespace ApecShield.Domain.Sessions;

/// <summary>Lifecycle of a classroom exam session (F07).</summary>
public enum ExamSessionStatus
{
    /// <summary>Students join with the room PIN and wait.</summary>
    Lobby = 0,

    /// <summary>"Start for everyone" was pressed; late joins until the cutoff.</summary>
    Running = 1,

    /// <summary>No more joins; attempts already running continue to their deadline.</summary>
    Closed = 2,
}
