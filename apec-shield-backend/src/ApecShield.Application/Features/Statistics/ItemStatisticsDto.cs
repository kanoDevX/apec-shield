using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Statistics;

/// <summary>
/// Item analysis of one question over the analysed attempts.
/// <para>
/// <c>Difficulty</c>: mean share of points earned (p, 0–1; partial credit counts proportionally).
/// <c>Discrimination</c>: p of the upper 27 % minus p of the lower 27 % (by total percent).
/// <c>PointBiserial</c>: correlation between the item score and the total percent.
/// <c>ReviewReasons</c>: <c>TOO_HARD</c> (p &lt; 0.2), <c>TOO_EASY</c> (p &gt; 0.95), <c>LOW_DISCRIMINATION</c> (D &lt; 0.1).
/// </para>
/// </summary>
public sealed record ItemStatisticsDto(
    Guid QuestionId,
    int OrderIndex,
    QuestionType Type,
    string Text,
    decimal MaxPoints,
    int Served,
    int Answered,
    decimal? Difficulty,
    decimal? Discrimination,
    decimal? PointBiserial,
    long? AverageTimeMs,
    long? MedianTimeMs,
    IReadOnlyList<OptionFrequencyDto> Options,
    string? MostCommonWrongAnswer,
    bool NeedsReview,
    IReadOnlyList<string> ReviewReasons);
