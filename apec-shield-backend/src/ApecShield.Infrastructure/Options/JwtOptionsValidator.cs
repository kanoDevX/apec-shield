using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Options;

/// <summary>Rejects missing or weak signing keys so the app fails fast at startup.</summary>
internal sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var failures = new List<string>();
        CheckKey(options.SigningKey, "Jwt:SigningKey", required: true, failures);
        CheckKey(options.PreviousSigningKey, "Jwt:PreviousSigningKey", required: false, failures);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void CheckKey(string? value, string setting, bool required, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                failures.Add($"{setting} is missing. Set it via environment variable or user secrets.");
            }

            return;
        }

        if (!SecretKeys.TryDecode(value, out var bytes) || bytes.Length < JwtOptions.MinimumKeyBytes)
        {
            failures.Add($"{setting} must be base64 and at least {JwtOptions.MinimumKeyBytes} bytes.");
        }
    }
}
