namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of a question import: a draft the teacher reviews before inserting.</summary>
internal sealed record ImportDraft(
    IReadOnlyList<DraftQuestion> Questions,
    string? DetectedLanguage = null,
    IReadOnlyList<string>? Warnings = null,
    ImportStats? Stats = null);
