using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>A search hit: enough to list and pick questions without loading versions.</summary>
public sealed record BankQuestionSummaryDto(
    Guid Id,
    Guid CategoryId,
    QuestionType Type,
    Difficulty Difficulty,
    string Preview,
    IReadOnlyList<string> Tags,
    int CurrentVersionNo,
    QuestionSource Source,
    bool IsArchived,
    DateTimeOffset UpdatedAt);
