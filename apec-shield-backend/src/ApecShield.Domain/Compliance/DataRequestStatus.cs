namespace ApecShield.Domain.Compliance;

public enum DataRequestStatus
{
    Pending = 0,

    /// <summary>Export ready, or the account fully anonymised.</summary>
    Completed = 1,

    /// <summary>Erasure done only in part: official records the college must keep stay linked to the account.</summary>
    Restricted = 2,

    Rejected = 3,
}
