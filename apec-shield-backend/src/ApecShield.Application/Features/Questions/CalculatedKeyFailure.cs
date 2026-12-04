using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using FluentValidation;
using FluentValidation.Results;

namespace ApecShield.Application.Features.Questions;

/// <summary>
/// Reports the first problem of a calculated key under its own code (<c>FORMULA_INVALID</c>, <c>UNKNOWN_VARIABLE</c>,
/// <c>CALC_TOLERANCE_INVALID</c>, …); a formula problem also carries its character position (<c>values.position</c>).
/// </summary>
internal static class CalculatedKeyFailure
{
    public static void Report<T>(CalculatedKey key, ValidationContext<T> context, string property)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(context);
        if (key.Validate(QuestionType.Calculated) is not { } problem)
        {
            return;
        }

        var formula = key.FormulaProblem();
        context.AddFailure(new ValidationFailure(property, problem)
        {
            ErrorCode = problem,
            CustomState = formula is not null && string.Equals(formula.Code, problem, StringComparison.Ordinal) ? formula.Position : null,
        });
    }
}
