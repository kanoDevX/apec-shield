using System.Text;
using ApecShield.Infrastructure.Identity.Passwords;
using ApecShield.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Infrastructure.Identity;

/// <summary>ASP.NET Core Identity configuration (spec §10 #08, #09, #15).</summary>
public static class IdentitySetup
{
    /// <summary>PBKDF2-HMAC-SHA512 iterations (OWASP 2023+ recommendation for SHA-512 is ≥ 210 000).</summary>
    public const int PasswordIterations = 600_000;

    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    internal static void AddIdentityStore(this IServiceCollection services)
    {
        services.Configure<PasswordHasherOptions>(o =>
        {
            o.CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3;
            o.IterationCount = PasswordIterations;
        });

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789._-";

                // Length + "3 of 4 classes" + common list + user info are custom validators below.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 4;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = LockoutDuration;
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<ApecShieldDbContext>()
            .AddPasswordValidator<CharacterClassesPasswordValidator>()
            .AddPasswordValidator<CommonPasswordValidator>()
            .AddPasswordValidator<UserInfoPasswordValidator>();
    }

    /// <summary>Maps Identity error codes (PascalCase) to API codes (UPPER_SNAKE).</summary>
    public static string MapErrorCode(string identityCode)
    {
        ArgumentNullException.ThrowIfNull(identityCode);
        if (string.Equals(identityCode, "PasswordMismatch", StringComparison.Ordinal))
        {
            return "CURRENT_PASSWORD_INVALID";
        }

        if (identityCode.Contains('_', StringComparison.Ordinal))
        {
            return identityCode; // already one of ours
        }

        var builder = new StringBuilder(identityCode.Length + 8);
        for (var i = 0; i < identityCode.Length; i++)
        {
            var c = identityCode[i];
            if (i > 0 && char.IsUpper(c))
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(c));
        }

        return builder.ToString();
    }
}
