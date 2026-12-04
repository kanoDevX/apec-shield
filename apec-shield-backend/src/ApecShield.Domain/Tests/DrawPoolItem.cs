using ApecShield.Domain.Bank;
using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Tests;

/// <summary>A current bank version that belongs to the pool of a draw rule at publish time.</summary>
public sealed record DrawPoolItem(QuestionContent Content, BankVersionRef Version);
