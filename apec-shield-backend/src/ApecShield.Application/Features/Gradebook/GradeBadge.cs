namespace ApecShield.Application.Features.Gradebook;

/// <summary>Status badges of a gradebook cell.</summary>
public enum GradeBadge
{
    /// <summary>No finished attempt (counts as 0% in the total).</summary>
    Missing = 0,
    InProgress = 1,
    PendingGrading = 2,

    /// <summary>The counted attempt has recorded violations.</summary>
    Violation = 3,

    /// <summary>The counted attempt was terminated (violation, connection lost or by the teacher).</summary>
    Terminated = 4,

    /// <summary>An appeal on this test is open.</summary>
    AppealOpen = 5,
}
