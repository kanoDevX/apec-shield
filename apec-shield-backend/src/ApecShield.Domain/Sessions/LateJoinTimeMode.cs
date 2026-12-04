namespace ApecShield.Domain.Sessions;

/// <summary>Where a late joiner's time is counted from (F07).</summary>
public enum LateJoinTimeMode
{
    /// <summary>Everyone ends at the same time: the duration counts from the session start.</summary>
    FromSessionStart = 0,

    /// <summary>The late joiner gets the full duration from their own start.</summary>
    FromOwnStart = 1,
}
