namespace ApecShield.Application.Features.Grading;

/// <summary>Outcome of grading one answer.</summary>
/// <param name="Points">Points awarded (0 for unanswered or manually graded questions).</param>
/// <param name="IsCorrect">Whether the answer earned full points.</param>
/// <param name="PendingManual">The question needs a teacher's grade (essays).</param>
public sealed record QuestionGrade(decimal Points, bool IsCorrect, bool PendingManual)
{
    public static QuestionGrade Zero { get; } = new(0, IsCorrect: false, PendingManual: false);

    public static QuestionGrade Manual { get; } = new(0, IsCorrect: false, PendingManual: true);
}
