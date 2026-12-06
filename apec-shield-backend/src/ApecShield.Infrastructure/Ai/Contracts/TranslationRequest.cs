namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>POST /v1/jobs/translation</c> (F22): question content only, never students or results.</summary>
internal sealed record TranslationRequest(
    Guid JobId,
    string SourceLanguage,
    string TargetLanguage,
    IReadOnlyList<TranslationQuestion> Questions);
