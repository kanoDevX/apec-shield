using ApecShield.Application.Features.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>
/// Create a bank question in <see cref="CategoryId"/>, or save a new version of one (the category is then
/// ignored: use the bulk move). <see cref="RowVersion"/> guards against concurrent edits.
/// </summary>
public sealed record SaveBankQuestionRequest(
    Guid CategoryId,
    SaveQuestionRequest Question,
    IReadOnlyList<string>? Tags = null,
    string? RowVersion = null);
