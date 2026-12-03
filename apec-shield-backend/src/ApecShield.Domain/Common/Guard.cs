namespace ApecShield.Domain.Common;

/// <summary>Small invariant helpers that throw <see cref="DomainException"/> with stable codes.</summary>
public static class Guard
{
    public static string NotBlank(string? value, string code, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, "Value is required.", DomainErrorKind.Validation);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException(code, $"Value must be at most {maxLength} characters.", DomainErrorKind.Validation);
        }

        return trimmed;
    }

    public static string? Optional(string? value, string code, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return NotBlank(value, code, maxLength);
    }

    public static Guid NotEmpty(Guid value, string code)
    {
        if (value == Guid.Empty)
        {
            throw new DomainException(code, "Identifier is required.", DomainErrorKind.Validation);
        }

        return value;
    }

    public static void That(bool condition, string code, string? message = null,
        DomainErrorKind kind = DomainErrorKind.Validation)
    {
        if (!condition)
        {
            throw new DomainException(code, message, kind);
        }
    }
}
