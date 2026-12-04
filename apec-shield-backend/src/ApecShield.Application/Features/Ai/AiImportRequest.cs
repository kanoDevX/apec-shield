namespace ApecShield.Application.Features.Ai;

/// <summary>Form fields of <c>POST /ai/import</c> (besides the file).</summary>
public sealed record AiImportRequest(Guid TestId, bool SuggestAnswers, decimal DefaultPoints)
{
    public const decimal MinPoints = 0.25m;
    public const decimal MaxPoints = 100m;
}
