namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Instant feedback after answering a practice question (F10): the result, the correct answer in the attempt's own
/// option ids and the explanation. Never sent for Exam or Quiz attempts.
/// </summary>
public sealed record PracticeFeedbackDto(
    bool? IsCorrect,
    decimal Points,
    decimal MaxPoints,
    bool PendingManual,
    IReadOnlyList<string> CorrectOptionIds,
    IReadOnlyList<PracticePairDto> CorrectPairs,
    IReadOnlyList<string> AcceptedAnswers,
    IReadOnlyDictionary<string, IReadOnlyList<string>> AcceptedBlanks,
    string? CorrectValue,
    string? Explanation);
