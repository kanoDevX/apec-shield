namespace ApecShield.Application.Features.Compliance;

public static class ComplianceErrors
{
    /// <summary>A privacy notice or terms version the caller has not accepted is in force (403 on every other endpoint).</summary>
    public const string ConsentRequired = "CONSENT_REQUIRED";
    public const string ConsentVersionMismatch = "CONSENT_VERSION_MISMATCH";
    public const string NoPolicy = "PRIVACY_POLICY_NOT_PUBLISHED";
    public const string LegalNotFound = "LEGAL_DOCUMENT_NOT_FOUND";
    public const string LegalKindUnknown = "LEGAL_KIND_UNKNOWN";
    public const string RequestNotFound = "DATA_REQUEST_NOT_FOUND";
    public const string RequestNotPending = "DATA_REQUEST_NOT_PENDING";
    public const string RequestAlreadyOpen = "DATA_REQUEST_ALREADY_OPEN";
    public const string RequestRateLimited = "DATA_REQUEST_RATE_LIMITED";
    public const string ExportUnavailable = "DATA_EXPORT_UNAVAILABLE";
    public const string EraseAdmin = "DATA_ERASE_ADMIN_FORBIDDEN";

    /// <summary>A minor tried to sign in without a guardian consent on file (spec §14 #17).</summary>
    public const string GuardianConsentRequired = "GUARDIAN_CONSENT_REQUIRED";
    public const string GuardianNotMinor = "GUARDIAN_CONSENT_NOT_MINOR";
    public const string GuardianNotOnFile = "GUARDIAN_CONSENT_NOT_ON_FILE";
    public const string UnsubscribeInvalid = "UNSUBSCRIBE_TOKEN_INVALID";
}
