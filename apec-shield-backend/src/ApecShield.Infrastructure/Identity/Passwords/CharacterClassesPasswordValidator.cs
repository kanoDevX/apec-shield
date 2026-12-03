using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity.Passwords;

/// <summary>Requires at least 3 of 4 character classes: lower case, upper case, digit, symbol.</summary>
internal sealed class CharacterClassesPasswordValidator : IPasswordValidator<AppUser>
{
    public const string ErrorCode = "PASSWORD_TOO_SIMPLE";

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = ErrorCode }));
        }

        var classes = 0;
        classes += password.Any(char.IsLower) ? 1 : 0;
        classes += password.Any(char.IsUpper) ? 1 : 0;
        classes += password.Any(char.IsDigit) ? 1 : 0;
        classes += password.Any(c => !char.IsLetterOrDigit(c)) ? 1 : 0;

        return Task.FromResult(classes >= 3
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = ErrorCode, Description = "Use at least 3 of: lower case, upper case, digits, symbols." }));
    }
}
