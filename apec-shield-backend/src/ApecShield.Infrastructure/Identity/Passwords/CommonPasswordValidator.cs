using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity.Passwords;

/// <summary>
/// Rejects common and trivially derived passwords. The embedded list (<c>Resources/common-passwords.txt</c>)
/// is matched after normalization: lower case, leetspeak folded (0→o, 1→i, 3→e, 4→a, 5→s, 7→t, @→a, $→s),
/// and trailing digits/symbols removed — so <c>Qwerty2025!</c> or <c>P@ssw0rd1</c> are caught as well.
/// Sequences (<c>12345678</c>, <c>abcdefgh</c>) and single-character repeats are rejected too.
/// To use a larger breach list, replace the resource file (one password per line).
/// </summary>
internal sealed class CommonPasswordValidator : IPasswordValidator<AppUser>
{
    public const string ErrorCode = "PASSWORD_TOO_COMMON";

    private static readonly Lazy<FrozenSet<string>> CommonPasswords = new(Load);

    public static int Count => CommonPasswords.Value.Count;

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password) =>
        Task.FromResult(IsCommon(password)
            ? IdentityResult.Failed(new IdentityError { Code = ErrorCode, Description = "This password is too common." })
            : IdentityResult.Success);

    internal static bool IsCommon(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return true;
        }

        var lower = password.ToLower(CultureInfo.InvariantCulture);
        var normalized = Normalize(lower);
        var set = CommonPasswords.Value;
        return set.Contains(lower) || set.Contains(normalized) || normalized.Length < 4
            || IsSequenceOrRepeat(normalized);
    }

    private static string Normalize(string lower)
    {
        // Leetspeak folding is 1:1, so indexes of the folded string match the original.
        var folded = new StringBuilder(lower.Length);
        foreach (var c in lower)
        {
            folded.Append(c switch
            {
                '0' => 'o',
                '1' or '!' => 'i',
                '3' => 'e',
                '4' or '@' => 'a',
                '5' or '$' => 's',
                '7' => 't',
                _ => c,
            });
        }

        // Strip a trailing counter/year/symbol suffix of the original: password2025!, qwerty123
        var end = lower.Length;
        while (end > 0 && !char.IsLetter(lower[end - 1]))
        {
            end--;
        }

        return end >= 4 ? folded.ToString(0, end) : folded.ToString();
    }

    private static bool IsSequenceOrRepeat(string value)
    {
        if (value.Distinct().Count() <= 2)
        {
            return true;
        }

        var ascending = true;
        var descending = true;
        for (var i = 1; i < value.Length; i++)
        {
            ascending &= value[i] == value[i - 1] + 1;
            descending &= value[i] == value[i - 1] - 1;
        }

        return ascending || descending;
    }

    private static FrozenSet<string> Load()
    {
        var assembly = typeof(CommonPasswordValidator).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("common-passwords.txt", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("Common password list is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var set = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith('#'))
            {
                set.Add(trimmed.ToLower(CultureInfo.InvariantCulture));
            }
        }

        return set.ToFrozenSet(StringComparer.Ordinal);
    }
}
