using System.Security.Cryptography;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Chooses and orders the questions of a new attempt with a cryptographically secure RNG: a random
/// subset of the fixed questions when <c>QuestionsPerAttempt</c> is set, then the random draws of the draw
/// rules (<see cref="DrawPlanner"/>), shuffled questions and options when enabled.
/// Ordering questions are always shuffled (their natural order is the answer) and the right column
/// of a matching question is always shuffled. Calculated questions get their own variable values (BE11): questions
/// sharing a <see cref="CalculatedKey.SharedVariableGroup"/> reuse the values of same-named variables.
/// </summary>
internal static class AttemptPlanner
{
    public static IReadOnlyList<AttemptQuestionSeed> Plan(Test test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var fixedQuestions = test.FixedQuestions.OrderBy(q => q.OrderIndex).ToArray();
        var questions = fixedQuestions;
        if (test.QuestionsPerAttempt is { } take && take < questions.Length)
        {
            var pool = questions.ToArray();
            RandomNumberGenerator.Shuffle(pool.AsSpan());
            questions = pool.Take(take).OrderBy(q => q.OrderIndex).ToArray();
        }

        // Bank questions already in the test as fixed questions are never drawn again (they were also left out
        // of the frozen pools at publish).
        var used = fixedQuestions.Where(q => q.BankQuestionId is not null).Select(q => q.BankQuestionId!.Value).ToHashSet();
        questions = [.. questions, .. DrawPlanner.Draw(test, used)];

        if (test.ShuffleQuestions)
        {
            RandomNumberGenerator.Shuffle(questions.AsSpan());
        }

        var groups = new Dictionary<string, Dictionary<string, decimal>>(StringComparer.Ordinal);
        return questions.Select(q =>
            {
                var variant = VariantFor(q, groups);
                return new AttemptQuestionSeed(q.Id, OrderFor(q, test.ShuffleOptions)?.Serialize(), q.BankQuestionVersionId,
                    variant?.ValuesJson(), variant?.Expected);
            })
            .ToList();
    }

    private static CalculatedVariant? VariantFor(Question question, Dictionary<string, Dictionary<string, decimal>> groups)
    {
        if (question.AnswerKey is not CalculatedKey key)
        {
            return null;
        }

        if (key.SharedVariableGroup is null)
        {
            return CalculatedSampler.Sample(key, RandomNumberGenerator.GetInt32);
        }

        if (!groups.TryGetValue(key.SharedVariableGroup, out var shared))
        {
            shared = new Dictionary<string, decimal>(StringComparer.Ordinal);
            groups[key.SharedVariableGroup] = shared;
        }

        var variant = CalculatedSampler.Sample(key, RandomNumberGenerator.GetInt32, shared);
        foreach (var (name, value) in variant.Values)
        {
            shared.TryAdd(name, value);
        }

        return variant;
    }

    private static OptionOrder? OrderFor(Question question, bool shuffleOptions)
    {
        switch (question.Type)
        {
            case QuestionType.Ordering:
                return new OptionOrder(Options: ShuffledAvoidingIdentity(question.Options.Count));
            case QuestionType.SingleChoice or QuestionType.MultipleChoice:
                return shuffleOptions ? new OptionOrder(Options: Shuffled(question.Options.Count)) : null;
            case QuestionType.Matching when question.AnswerKey is MatchingKey key:
                var count = key.Pairs.Count;
                return new OptionOrder(
                    Left: shuffleOptions ? Shuffled(count) : null,
                    Right: ShuffledAvoidingIdentity(count));
            default:
                return null;
        }
    }

    private static int[] Shuffled(int count)
    {
        var order = Enumerable.Range(0, count).ToArray();
        RandomNumberGenerator.Shuffle(order.AsSpan());
        return order;
    }

    /// <summary>A shuffle that is not the identity (when there are at least two items).</summary>
    private static int[] ShuffledAvoidingIdentity(int count)
    {
        var order = Shuffled(count);
        for (var tries = 0; count > 1 && tries < 10 && IsIdentity(order); tries++)
        {
            order = Shuffled(count);
        }

        return order;
    }

    private static bool IsIdentity(int[] order) => order.Select((value, index) => value == index).All(same => same);
}
