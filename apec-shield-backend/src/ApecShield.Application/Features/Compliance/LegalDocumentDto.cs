using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// A legal text. <see cref="Body"/> is sanitised HTML rendered from the Markdown with the college's details filled in.
/// <see cref="BodyMarkdown"/> (the source) and <see cref="ReviewNotice"/> are only given to the Admin.
/// </summary>
public sealed record LegalDocumentDto(
    LegalDocumentKind Kind,
    int Version,
    string Language,
    string Title,
    string Body,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt = null,
    bool IsCurrent = false,
    string? BodyMarkdown = null,
    bool NeedsLegalReview = false,
    string? ReviewNotice = null);
