using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Ai.Requests;

/// <summary>Everything an attempt analysis is built from (loaded in a system scope).</summary>
/// <param name="Attempt">The finished attempt with its questions.</param>
/// <param name="Test">Its test.</param>
/// <param name="Questions">The questions of the attempt, with options.</param>
/// <param name="Visits">The attempt's question visits.</param>
/// <param name="Violations">The attempt's anti-cheat events.</param>
/// <param name="CohortRows">Question rows of the other finished attempts of the test.</param>
/// <param name="CohortAttempts">Number of finished attempts of the test, this one included.</param>
internal sealed record AttemptAnalysisSource(
    Attempt Attempt,
    Test Test,
    IReadOnlyList<Question> Questions,
    IReadOnlyList<QuestionVisit> Visits,
    IReadOnlyList<ViolationEvent> Violations,
    IReadOnlyList<AttemptQuestion> CohortRows,
    int CohortAttempts);
