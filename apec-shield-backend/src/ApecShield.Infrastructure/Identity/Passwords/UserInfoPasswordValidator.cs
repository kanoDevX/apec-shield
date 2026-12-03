using System.Globalization;
using ApecShield.Application.Common.Text;
using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity.Passwords;

/// <summary>Rejects passwords that contain the user name or a part (≥ 3 letters) of the full name.</summary>
internal sealed class UserInfoPasswordValidator : IPasswordValidator<AppUser>
{
    public const string ErrorCode = "PASSWORD_CONTAINS_USER_INFO";

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        var lowered = password.ToLower(CultureInfo.InvariantCulture);
        var latin = Transliterator.ToLatin(password).Replace(" ", string.Empty, StringComparison.Ordinal);
        var fragments = new List<string>();
        if (!string.IsNullOrWhiteSpace(user.UserName))
        {
            fragments.Add(user.UserName.ToLower(CultureInfo.InvariantCulture));
            fragments.AddRange(user.UserName.ToLower(CultureInfo.InvariantCulture).Split(['.', '-', '_'], StringSplitOptions.RemoveEmptyEntries));
        }

        foreach (var part in (user.FullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            fragments.Add(part.ToLower(CultureInfo.InvariantCulture));
            fragments.Add(Transliterator.ToLatin(part).Trim());
        }

        var contains = fragments.Where(f => f.Length >= 3)
            .Any(f => lowered.Contains(f, StringComparison.Ordinal) || latin.Contains(f, StringComparison.Ordinal));

        return Task.FromResult(contains
            ? IdentityResult.Failed(new IdentityError { Code = ErrorCode, Description = "The password must not contain your name or login." })
            : IdentityResult.Success);
    }
}
