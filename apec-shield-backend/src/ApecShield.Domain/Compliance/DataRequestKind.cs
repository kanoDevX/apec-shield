namespace ApecShield.Domain.Compliance;

public enum DataRequestKind
{
    /// <summary>A copy of the personal data (JSON + PDF summary in a zip).</summary>
    Export = 0,

    /// <summary>Erasure: everything that need not be kept is deleted or anonymised.</summary>
    Erase = 1,
}
