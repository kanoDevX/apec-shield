namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// A formula that cannot be parsed. <see cref="Code"/> is a stable error code for the teacher UI and
/// <see cref="Position"/> the 0-based character index the problem was found at.
/// </summary>
public sealed class FormulaException : Exception
{
    public FormulaException(string code, int position)
        : base($"{code} at {position}")
    {
        Code = code;
        Position = position;
    }

    public FormulaException()
        : this(FormulaErrors.Invalid, 0)
    {
    }

    public FormulaException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = FormulaErrors.Invalid;
    }

    public string Code { get; }

    public int Position { get; }
}
