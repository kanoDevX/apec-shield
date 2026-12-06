namespace ApecShield.Application.Features.Compliance;

/// <summary>A published version of a legal text: when it was put in force, its languages, whether it is in force now.</summary>
public sealed record LegalVersionDto(int Version, DateTimeOffset PublishedAt, IReadOnlyList<string> Languages, bool IsCurrent);
