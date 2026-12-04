namespace ApecShield.Domain.Questions.Calculated;

/// <summary>Error codes of <see cref="Formula.Parse"/> (documented in docs/ERROR_CODES.md).</summary>
public static class FormulaErrors
{
    public const string Empty = "FORMULA_EMPTY";
    public const string TooLong = "FORMULA_TOO_LONG";
    public const string Invalid = "FORMULA_INVALID";
    public const string InvalidCharacter = "FORMULA_INVALID_CHARACTER";
    public const string InvalidNumber = "FORMULA_INVALID_NUMBER";
    public const string UnbalancedParentheses = "FORMULA_UNBALANCED_PARENTHESES";
    public const string UnknownVariable = "UNKNOWN_VARIABLE";
    public const string UnknownFunction = "UNKNOWN_FUNCTION";
    public const string ArgumentCount = "FORMULA_ARGUMENT_COUNT";
    public const string TooDeep = "FORMULA_TOO_DEEP";
    public const string TooComplex = "FORMULA_TOO_COMPLEX";
    public const string Unstable = "FORMULA_UNSTABLE";
}
