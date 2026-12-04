namespace ApecShield.Domain.Questions.Calculated;

internal readonly record struct FormulaToken(FormulaTokenKind Kind, string Text, int Position, double Number = 0);
