namespace ApecShield.Domain.Compliance;

/// <summary>Public legal texts (spec §14 #01, #02, #04). Users accept Privacy and Terms; the cookie policy is information only.</summary>
public enum LegalDocumentKind
{
    Privacy = 0,
    Terms = 1,
    Cookies = 2,
}
