namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Suggested grades for the essays of one question (F24). Without <see cref="AttemptIds"/> the essays of finished
/// attempts that are not graded manually yet are used, at most <see cref="MaxEssays"/>.
/// </summary>
public sealed record AiEssayAssistRequest(Guid TestId, Guid QuestionId, IReadOnlyList<Guid>? AttemptIds = null)
{
    public const int MaxEssays = 100;
}
