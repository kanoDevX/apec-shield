using System.Reflection;
using ApecShield.Application.Features.Exam;

namespace ApecShield.UnitTests.Contracts;

/// <summary>
/// Student-facing DTOs must never carry anything that reveals the correct answer (spec §10 #06).
/// Every public type in <c>Features.Exam</c> is inspected, including nested property types.
/// </summary>
public sealed class StudentContractTests
{
    private static readonly string[] ForbiddenNames =
        ["IsCorrect", "AnswerKey", "Accepted", "CorrectAnswer", "Correct", "Rubric", "Tolerance", "Key", "Pairs"];

    /// <summary>
    /// Names that match a forbidden word but are allowed: anti-cheat settings shown before the start, and the instant
    /// feedback of a practice question (F10), sent only for practice attempts and only once that answer is final
    /// (<c>PracticeTestTests.Answers_GetInstantFeedback_AndAreFinal</c>; exams never get it —
    /// <c>ExamSessionApiTests.Pause_FreezesTheCountdownAndBlocksAnswers_ResumeRestoresIt</c>).
    /// </summary>
    private static readonly string[] Allowed =
    [
        "ExamRulesDto.BlurToleranceMs",
        "PracticeFeedbackDto.IsCorrect", "PracticeFeedbackDto.CorrectOptionIds", "PracticeFeedbackDto.CorrectPairs",
        "PracticeFeedbackDto.AcceptedAnswers", "PracticeFeedbackDto.AcceptedBlanks", "PracticeFeedbackDto.CorrectValue",
    ];

    [Fact]
    public void StudentDtos_HaveNoAnswerKeyMembers()
    {
        var studentTypes = typeof(StudentQuestionDto).Assembly.GetExportedTypes()
            .Where(t => string.Equals(t.Namespace, typeof(StudentQuestionDto).Namespace, StringComparison.Ordinal))
            .ToList();
        studentTypes.ShouldNotBeEmpty();

        var offending = studentTypes
            .SelectMany(t => Walk(t, []))
            .Where(p => ForbiddenNames.Any(n => p.Name.Contains(n, StringComparison.OrdinalIgnoreCase)))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
            .Where(name => !Allowed.Contains(name, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        offending.ShouldBeEmpty();
    }

    private static IEnumerable<PropertyInfo> Walk(Type type, HashSet<Type> seen)
    {
        if (!seen.Add(type) || type.Namespace?.StartsWith("ApecShield", StringComparison.Ordinal) != true)
        {
            yield break;
        }

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return property;
            var inner = property.PropertyType.IsGenericType ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;
            foreach (var nested in Walk(inner, seen))
            {
                yield return nested;
            }
        }
    }
}
