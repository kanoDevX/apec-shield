namespace ApecShield.Application.Features.Results;

/// <summary>Body of <c>POST /attempts/{id}/grade</c>.</summary>
public sealed record GradeAttemptRequest(IReadOnlyList<GradeItemRequest> Items)
{
    public const int MaxItems = 500;
}
