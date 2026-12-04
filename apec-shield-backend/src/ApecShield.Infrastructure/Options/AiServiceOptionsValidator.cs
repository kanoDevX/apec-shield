using System.Net;
using System.Text;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Options;

/// <summary>
/// Start-up validation of the AI service connection: the base URL must be plain http(s) to an allow-listed host
/// (no user info, query or fragment — SSRF), each secret long enough and the two signing secrets different.
/// Messages name the setting, never its value.
/// </summary>
internal sealed class AiServiceOptionsValidator : IValidateOptions<AiServiceOptions>
{
    public ValidateOptionsResult Validate(string? name, AiServiceOptions options)
    {
        var failures = new List<string>();
        CheckBaseUrl(options, failures);
        CheckSecret(options.InboundSecret, "AiService:InboundSecret (AI_INBOUND_SECRET)", failures);
        CheckSecret(options.CallbackSecret, "AiService:CallbackSecret (API_CALLBACK_SECRET)", failures);
        CheckSecret(options.PseudonymPepper, "AiService:PseudonymPepper (PSEUDONYM_PEPPER)", failures);
        if (!string.IsNullOrEmpty(options.InboundSecret)
            && string.Equals(options.InboundSecret, options.CallbackSecret, StringComparison.Ordinal))
        {
            failures.Add("AI_INBOUND_SECRET and API_CALLBACK_SECRET must be different secrets.");
        }

        CheckPreviousCallbackKey(options, failures);
        foreach (var network in options.CallbackAllowedNetworks)
        {
            if (!IPNetwork.TryParse(network, out _))
            {
                failures.Add($"AiService:CallbackAllowedNetworks contains an invalid CIDR range '{network}'.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void CheckBaseUrl(AiServiceOptions options, List<string> failures)
    {
        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            || (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || uri.Segments.Length > 1)
        {
            failures.Add("AiService:BaseUrl must be an absolute http(s) URL of the service root (no path, credentials, query or fragment).");
            return;
        }

        if (!options.AllowedHosts.Any(h => string.Equals(h, uri.Host, StringComparison.OrdinalIgnoreCase)))
        {
            failures.Add("AiService:BaseUrl host is not listed in AiService:AllowedHosts.");
        }
    }

    private static void CheckPreviousCallbackKey(AiServiceOptions options, List<string> failures)
    {
        var hasId = !string.IsNullOrEmpty(options.PreviousCallbackKeyId);
        var hasSecret = !string.IsNullOrEmpty(options.PreviousCallbackSecret);
        if (hasId != hasSecret)
        {
            failures.Add("AiService:PreviousCallbackKeyId and AiService:PreviousCallbackSecret are set together or not at all.");
            return;
        }

        if (!hasId)
        {
            return;
        }

        CheckSecret(options.PreviousCallbackSecret!, "AiService:PreviousCallbackSecret (API_CALLBACK_SECRET_PREVIOUS)", failures);
        if (string.Equals(options.PreviousCallbackKeyId, options.CallbackKeyId, StringComparison.Ordinal))
        {
            failures.Add("AiService:PreviousCallbackKeyId must differ from AiService:CallbackKeyId.");
        }

        if (string.Equals(options.PreviousCallbackSecret, options.InboundSecret, StringComparison.Ordinal))
        {
            failures.Add("API_CALLBACK_SECRET_PREVIOUS must differ from AI_INBOUND_SECRET.");
        }
    }

    private static void CheckSecret(string value, string setting, List<string> failures)
    {
        if (string.IsNullOrEmpty(value))
        {
            failures.Add($"{setting} is missing. Set it via environment variable or user secrets.");
        }
        else if (Encoding.UTF8.GetByteCount(value) < AiServiceOptions.MinimumSecretBytes || value.Distinct().Count() < 8)
        {
            failures.Add($"{setting} must be a random value of at least {AiServiceOptions.MinimumSecretBytes} bytes.");
        }
    }
}
