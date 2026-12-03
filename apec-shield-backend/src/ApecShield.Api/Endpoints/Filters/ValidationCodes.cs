using System.Text;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Turns FluentValidation output into the stable field codes of the API contract.</summary>
internal static class ValidationCodes
{
    /// <summary><c>Options[2].Text</c> → <c>options[2].text</c>.</summary>
    public static string FieldPath(string propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
        {
            return "body";
        }

        var segments = propertyName.Split('.');
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length > 0)
            {
                segments[i] = string.Concat(char.ToLowerInvariant(segment[0]).ToString(), segment.AsSpan(1));
            }
        }

        return string.Join('.', segments);
    }

    /// <summary>Built-in validator names become generic codes; custom codes pass through.</summary>
    public static string Normalize(string errorCode) => errorCode switch
    {
        "NotEmptyValidator" or "NotNullValidator" => "REQUIRED",
        "MaximumLengthValidator" => "TOO_LONG",
        "MinimumLengthValidator" => "TOO_SHORT",
        "LengthValidator" or "ExactLengthValidator" => "LENGTH",
        "RegularExpressionValidator" => "FORMAT",
        "EnumValidator" or "StringEnumValidator" => "UNKNOWN_VALUE",
        "InclusiveBetweenValidator" or "ExclusiveBetweenValidator" or "GreaterThanValidator"
            or "GreaterThanOrEqualValidator" or "LessThanValidator" or "LessThanOrEqualValidator" => "OUT_OF_RANGE",
        _ when errorCode.EndsWith("Validator", StringComparison.Ordinal) => ToUpperSnake(errorCode[..^"Validator".Length]),
        _ => errorCode,
    };

    private static string ToUpperSnake(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(name[i]));
        }

        return builder.ToString();
    }
}
