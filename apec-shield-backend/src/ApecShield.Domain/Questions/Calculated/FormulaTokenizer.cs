using System.Globalization;

namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// Splits a formula into tokens. Only ASCII digits, letters, <c>_</c>, <c>. + - * / ^ ( ) ,</c> and
/// whitespace are accepted; anything else is rejected with its position.
/// </summary>
internal static class FormulaTokenizer
{
    /// <summary>Longer identifiers are never a variable (16) or a function name.</summary>
    private const int MaxIdentifierLength = 32;

    public static List<FormulaToken> Tokenize(string text)
    {
        var tokens = new List<FormulaToken>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                i++;
            }
            else if (char.IsAsciiDigit(c) || c == '.')
            {
                tokens.Add(ReadNumber(text, ref i));
            }
            else if (char.IsAsciiLetter(c) || c == '_')
            {
                var start = i;
                while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                if (i - start > MaxIdentifierLength)
                {
                    throw new FormulaException(FormulaErrors.UnknownVariable, start);
                }

                tokens.Add(new FormulaToken(FormulaTokenKind.Identifier, text[start..i], start));
            }
            else
            {
                tokens.Add(Symbol(c, i));
                i++;
            }
        }

        tokens.Add(new FormulaToken(FormulaTokenKind.End, string.Empty, text.Length));
        return tokens;
    }

    private static FormulaToken Symbol(char c, int position) => c switch
    {
        '+' or '-' or '*' or '/' or '^' => new FormulaToken(FormulaTokenKind.Operator, c.ToString(), position),
        '(' => new FormulaToken(FormulaTokenKind.OpenParen, "(", position),
        ')' => new FormulaToken(FormulaTokenKind.CloseParen, ")", position),
        ',' => new FormulaToken(FormulaTokenKind.Comma, ",", position),
        _ => throw new FormulaException(FormulaErrors.InvalidCharacter, position),
    };

    /// <summary><c>12</c>, <c>1.5</c>, <c>.5</c>, <c>2e-3</c>, <c>6.02E23</c>.</summary>
    private static FormulaToken ReadNumber(string text, ref int i)
    {
        var start = i;
        SkipDigits(text, ref i);
        if (i < text.Length && text[i] == '.')
        {
            i++;
            SkipDigits(text, ref i);
        }

        if (i < text.Length && text[i] is 'e' or 'E')
        {
            var exponent = i + 1;
            if (exponent < text.Length && text[exponent] is '+' or '-')
            {
                exponent++;
            }

            if (exponent < text.Length && char.IsAsciiDigit(text[exponent]))
            {
                i = exponent;
                SkipDigits(text, ref i);
            }
        }

        var raw = text[start..i];
        if (!double.TryParse(raw, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
        {
            throw new FormulaException(FormulaErrors.InvalidNumber, start);
        }

        // "2.5.1" or "3x": a number must not run straight into another number or a name.
        if (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] is '.' or '_'))
        {
            throw new FormulaException(FormulaErrors.InvalidNumber, start);
        }

        return new FormulaToken(FormulaTokenKind.Number, raw, start, value);
    }

    private static void SkipDigits(string text, ref int i)
    {
        while (i < text.Length && char.IsAsciiDigit(text[i]))
        {
            i++;
        }
    }
}
