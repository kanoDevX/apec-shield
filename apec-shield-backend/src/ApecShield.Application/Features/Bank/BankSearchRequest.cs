using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>
/// Bank search. <see cref="Query"/> matches the plain text of question, options and explanation (case- and
/// accent-insensitive substring). <see cref="Tags"/> must all be present. <see cref="UsedInTest"/> filters by
/// whether any of the caller's tests contains the question; <see cref="CreatedByAi"/> by AI origin.
/// </summary>
public sealed record BankSearchRequest(
    Guid? CategoryId = null,
    bool IncludeSubcategories = true,
    string? Query = null,
    QuestionType? Type = null,
    Difficulty? Difficulty = null,
    IReadOnlyList<string>? Tags = null,
    bool? UsedInTest = null,
    bool? CreatedByAi = null,
    bool IncludeArchived = false,
    int Page = 1,
    int PageSize = 25);
