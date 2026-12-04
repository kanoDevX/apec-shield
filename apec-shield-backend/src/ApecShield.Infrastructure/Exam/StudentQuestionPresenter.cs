using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Projects a question of an attempt to the student DTO: text, image, options in the attempt's order
/// with opaque ids, and the saved answer. Keys, correctness flags and explanations are never read here.
/// </summary>
internal sealed class StudentQuestionPresenter(OpaqueIds ids, AnswerTranslator translator)
{
    public StudentQuestionDto Present(Attempt attempt, AttemptQuestion item, Question question, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(question);
        var order = OptionOrder.Parse(item.OptionOrderJson);
        IReadOnlyList<StudentOptionDto> options = [];
        IReadOnlyList<StudentOptionDto> targets = [];
        if (QuestionTypeRules.UsesOptions(question.Type))
        {
            var natural = question.Options.OrderBy(o => o.OrderIndex).ToList();
            options = OptionOrder.Apply(natural, order.Options)
                .Select(o => new StudentOptionDto(ids.ForOption(attempt.Id, o.Id).ToString(), o.Text))
                .ToList();
        }
        else if (question.AnswerKey is MatchingKey matching)
        {
            options = OptionOrder.Apply(matching.Pairs, order.Left)
                .Select(p => new StudentOptionDto(ids.ForMatchItem(attempt.Id, p.Id, right: false), p.Left))
                .ToList();
            targets = OptionOrder.Apply(matching.Pairs, order.Right)
                .Select(p => new StudentOptionDto(ids.ForMatchItem(attempt.Id, p.Id, right: true), p.Right))
                .ToList();
        }

        return new StudentQuestionDto(
            question.Id,
            item.Position,
            attempt.Questions.Count,
            question.Type,
            TextFor(item, question, language),
            question.Points,
            question.ImageFileId,
            question.ImageAltText,
            options,
            targets,
            (question.AnswerKey as EssayKey)?.MaxWords,
            translator.ToOpaque(attempt.Id, question, item.Answer),
            question.AnswerKey switch
            {
                NumericKey numeric => numeric.Unit,
                CalculatedKey calculated => calculated.Unit,
                _ => null,
            },
            item.QuestionDeadlineAt);
    }

    /// <summary>The text with a calculated question's <c>{name}</c> placeholders replaced by this attempt's values.</summary>
    public static string TextFor(AttemptQuestion item, Question question, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(question);
        return question.AnswerKey is CalculatedKey key && item.VariablesJson is not null
            ? CalculatedText.Substitute(question.Text, key, CalculatedVariant.ParseValues(item.VariablesJson), language)
            : question.Text;
    }
}
