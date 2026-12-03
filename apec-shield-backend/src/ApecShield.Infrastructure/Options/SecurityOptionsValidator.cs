using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Options;

/// <summary>Fails start-up when the IP hash key is missing or shorter than 256 bits.</summary>
internal sealed class SecurityOptionsValidator : IValidateOptions<SecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, SecurityOptions options)
    {
        if (!SecretKeys.TryDecode(options.IpHashKey, out var key) || key.Length < JwtOptions.MinimumKeyBytes)
        {
            return ValidateOptionsResult.Fail(
                $"Security:IpHashKey must be base64 of at least {JwtOptions.MinimumKeyBytes} random bytes.");
        }

        return ValidateOptionsResult.Success;
    }
}
