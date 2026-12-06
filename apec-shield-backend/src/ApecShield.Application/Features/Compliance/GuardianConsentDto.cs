namespace ApecShield.Application.Features.Compliance;

/// <summary>Admin view of a minor's guardian consent. Teachers never see this; they only see whether a student can sign in.</summary>
public sealed record GuardianConsentDto(Guid StudentId, string FullName, string UserName, string? GroupName, bool IsMinor,
    bool ConsentOnFile, string? DocumentRef, DateTimeOffset? RecordedAt, DateTimeOffset? RevokedAt, string? RevokeReason);
