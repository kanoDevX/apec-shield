using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity.Passwords;

/// <summary>
/// Hashes <b>server-generated</b> temporary passwords with fewer PBKDF2 iterations so that bulk
/// imports of hundreds of students stay fast. This is safe because such passwords carry ≈ 80 bits of
/// entropy (brute force is infeasible regardless of the iteration count), they must be changed at
/// first login, and the regular hasher reports <c>SuccessRehashNeeded</c> for them, so the hash is
/// upgraded to the full iteration count on the first successful login. Never use it for user-chosen
/// passwords.
/// </summary>
public sealed class TemporaryPasswordHasher
{
    public const int Iterations = 100_000;

    private readonly PasswordHasher<AppUser> _hasher = new(Microsoft.Extensions.Options.Options.Create(
        new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3, IterationCount = Iterations }));

    public string Hash(AppUser user, string temporaryPassword) => _hasher.HashPassword(user, temporaryPassword);
}
