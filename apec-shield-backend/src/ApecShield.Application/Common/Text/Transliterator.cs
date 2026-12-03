using System.Globalization;
using System.Text;

namespace ApecShield.Application.Common.Text;

/// <summary>
/// Kazakh/Russian Cyrillic → ASCII Latin transliteration for login names (readable, lossy on purpose).
/// Kazakh letters follow the 2021 Latin alphabet where an ASCII form exists (қ→q, ғ→g, ң→ng, ә→a, ө→o, ұ/ү→u, і→i, һ→h).
/// </summary>
public static class Transliterator
{
    private static readonly Dictionary<char, string> Map = new()
    {
        ['а'] = "a", ['ә'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['ғ'] = "g", ['д'] = "d",
        ['е'] = "e", ['ё'] = "yo", ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k",
        ['қ'] = "q", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['ң'] = "ng", ['о'] = "o", ['ө'] = "o",
        ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u", ['ұ'] = "u", ['ү'] = "u",
        ['ф'] = "f", ['х'] = "kh", ['һ'] = "h", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "shch",
        ['ъ'] = "", ['ы'] = "y", ['і'] = "i", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
    };

    /// <summary>Lower-case ASCII; letters and digits are kept, everything else becomes a space.</summary>
    public static string ToLatin(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length + 8);
        foreach (var raw in value.ToLower(CultureInfo.InvariantCulture))
        {
            if (Map.TryGetValue(raw, out var latin))
            {
                builder.Append(latin);
            }
            else if (raw is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(raw);
            }
            else
            {
                var stripped = StripDiacritics(raw);
                builder.Append(stripped is >= 'a' and <= 'z' ? stripped : ' ');
            }
        }

        return builder.ToString();
    }

    private static char StripDiacritics(char c)
    {
        var decomposed = c.ToString().Normalize(NormalizationForm.FormD);
        return decomposed.Length > 0 ? decomposed[0] : c;
    }
}
