namespace ApecShield.Domain.Questions.Calculated;

internal enum FormulaTokenKind
{
    Number,
    Identifier,
    Operator,
    OpenParen,
    CloseParen,
    Comma,
    End,
}
