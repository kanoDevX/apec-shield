namespace ApecShield.Application.Features.Bank;

/// <summary>A bank question with its current version. <see cref="CanEdit"/>: owner or Editor share.</summary>
public sealed record BankQuestionDto(
    Guid Id,
    Guid CategoryId,
    IReadOnlyList<string> Tags,
    int CurrentVersionNo,
    bool IsArchived,
    bool CanEdit,
    BankVersionDto Current,
    string RowVersion);
