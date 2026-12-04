using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Grading;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Instant feedback of a practice question (F10): the answer is graded at once (and the grade stored on the slot),
/// and the correct answer is shown in the attempt's own opaque ids, so the page can highlight its options without
/// learning any real id.
/// </summary>
internal sealed class PracticeFeedback(IGradingService grading, OpaqueIds ids)
{
    public PracticeFeedbackDto For(Attempt attempt, AttemptQuestion item, Question question, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(question);
        var grade = grading.Grade(question, item.Answer, item.ExpectedValue);
        if (!grade.PendingManual)
        {
            item.ApplyAutoGrade(grade.IsCorrect, grade.Points);
        }

        var options = question.Type == QuestionType.Ordering
            ? question.Options.OrderBy(o => o.OrderIndex)
            : question.Options.Where(o => o.IsCorrect).OrderBy(o => o.OrderIndex);
        var pairs = question.AnswerKey is MatchingKey matching
            ? matching.Pairs.Select(p => new PracticePairDto(
                ids.ForMatchItem(attempt.Id, p.Id, right: false), ids.ForMatchItem(attempt.Id, p.Id, right: true))).ToList()
            : [];
        return new PracticeFeedbackDto(
            grade.PendingManual ? null : grade.IsCorrect,
            grade.PendingManual ? 0 : grade.Points,
            question.Points,
            grade.PendingManual,
            options.Select(o => ids.ForOption(attempt.Id, o.Id).ToString()).ToList(),
            pairs,
            question.AnswerKey is ShortAnswerKey shortAnswer ? shortAnswer.Accepted : [],
            question.AnswerKey is FillInTheBlanksKey blanks
                ? blanks.Blanks.ToDictionary(b => b.Id, b => b.Accepted, StringComparer.Ordinal)
                : new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
            CorrectValue(question.AnswerKey, item, language),
            question.Explanation);
    }

    private static string? CorrectValue(AnswerKey? key, AttemptQuestion item, ContentLanguage language) => key switch
    {
        CalculatedKey calculated when item.ExpectedValue is { } expected =>
            CalculatedText.FormatAnswer(expected, calculated.AnswerDecimals, language),
        NumericKey numeric => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{numeric.Value}{(numeric.Unit is null ? string.Empty : " " + numeric.Unit)}"),
        TrueFalseKey trueFalse => trueFalse.Value ? "true" : "false",
        _ => null,
    };
}
