namespace ApecShield.Application.Common.Text;

/// <summary>
/// Suggests a login from a full name written as "Surname Name [Patronymic]": <c>surname.name</c>,
/// transliterated to ASCII, max <see cref="MaxLength"/> characters, made unique with a numeric suffix.
/// </summary>
public static class UserNameSuggester
{
    public const int MaxLength = 32;

    public static string Suggest(string fullName, Func<string, bool> isTaken)
    {
        ArgumentNullException.ThrowIfNull(isTaken);
        var parts = Transliterator.ToLatin(fullName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var baseName = parts.Length switch
        {
            0 => "user",
            1 => parts[0],
            _ => $"{parts[0]}.{parts[1]}",
        };

        if (baseName.Length > MaxLength - 3)
        {
            baseName = baseName[..(MaxLength - 3)].TrimEnd('.');
        }

        if (!isTaken(baseName))
        {
            return baseName;
        }

        for (var i = 2; i < 1000; i++)
        {
            var candidate = $"{baseName}{i}";
            if (!isTaken(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not find a free user name.");
    }
}
