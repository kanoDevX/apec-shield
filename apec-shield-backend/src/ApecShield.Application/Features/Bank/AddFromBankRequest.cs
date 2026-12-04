namespace ApecShield.Application.Features.Bank;

/// <summary>Adds copies of the current versions of bank questions to a draft test.</summary>
public sealed record AddFromBankRequest(IReadOnlyList<Guid> BankQuestionIds);
