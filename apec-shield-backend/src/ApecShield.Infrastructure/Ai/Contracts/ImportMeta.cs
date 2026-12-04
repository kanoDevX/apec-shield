namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>meta</c> part of <c>POST /v1/jobs/question-import</c> (spec §12.4).</summary>
internal sealed record ImportMeta(
    Guid JobId,
    string TeacherLanguage,
    string TargetTestLanguage,
    bool SuggestAnswers,
    decimal DefaultPoints,
    string FileName);
