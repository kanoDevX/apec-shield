using System.Globalization;
using System.Security.Cryptography;
using ApecShield.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity.Mfa;

/// <summary>
/// Authenticator data kept in <c>AspNetUserTokens</c>: the TOTP key (Identity), the last accepted time
/// step (prevents code reuse) and SHA-256 hashes of the recovery codes (never the codes themselves).
/// </summary>
public sealed class MfaStore(UserManager<AppUser> users, TimeProvider time)
{
    private const string Provider = "ApecShield";
    private const string LastStepName = "TotpLastStep";
    private const string RecoveryName = "RecoveryCodeHashes";
    private const int RecoveryCodeCount = 10;

    public async Task<string> ResetKeyAsync(AppUser user)
    {
        await users.ResetAuthenticatorKeyAsync(user);
        return (await users.GetAuthenticatorKeyAsync(user))!;
    }

    /// <summary>Verifies a TOTP code and rejects a code (time step) that was already used.</summary>
    public async Task<bool> VerifyCodeAsync(AppUser user, string? code)
    {
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        var step = Totp.Verify(key, code, time.GetUtcNow());
        if (step is null)
        {
            return false;
        }

        var lastRaw = await users.GetAuthenticationTokenAsync(user, Provider, LastStepName);
        if (long.TryParse(lastRaw, CultureInfo.InvariantCulture, out var last) && step <= last)
        {
            return false;
        }

        await users.SetAuthenticationTokenAsync(user, Provider, LastStepName, step.Value.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>Generates 10 new recovery codes (format <c>xxxxx-xxxxx</c>), stores their hashes, returns the codes.</summary>
    public async Task<IReadOnlyList<string>> RegenerateRecoveryCodesAsync(AppUser user)
    {
        const string alphabet = "abcdefghjkmnpqrstuvwxyz23456789";
        var codes = Enumerable.Range(0, RecoveryCodeCount).Select(_ =>
        {
            var chars = new char[11];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = i == 5 ? '-' : alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            }

            return new string(chars);
        }).ToList();

        await users.SetAuthenticationTokenAsync(user, Provider, RecoveryName,
            string.Join(';', codes.Select(c => TokenHashing.Sha256Hex(c))));
        return codes;
    }

    /// <summary>Consumes a recovery code (single use).</summary>
    public async Task<bool> RedeemRecoveryCodeAsync(AppUser user, string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var stored = await users.GetAuthenticationTokenAsync(user, Provider, RecoveryName);
        if (string.IsNullOrEmpty(stored))
        {
            return false;
        }

        var hash = TokenHashing.Sha256Hex(code.Trim().ToLowerInvariant());
        var hashes = stored.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        var match = hashes.FirstOrDefault(h => TokenHashing.FixedTimeEquals(h, hash));
        if (match is null)
        {
            return false;
        }

        hashes.Remove(match);
        await users.SetAuthenticationTokenAsync(user, Provider, RecoveryName, string.Join(';', hashes));
        return true;
    }

    /// <summary>Removes the authenticator and recovery codes (admin "reset MFA").</summary>
    public async Task ClearAsync(AppUser user)
    {
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.RemoveAuthenticationTokenAsync(user, Provider, RecoveryName);
        await users.RemoveAuthenticationTokenAsync(user, Provider, LastStepName);
        await users.ResetAuthenticatorKeyAsync(user);
    }

    public static string OtpAuthUri(string issuer, string account, string key) =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}" +
        $"?secret={key}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period=30";
}
