namespace ApecShield.Infrastructure.Options;

/// <summary>Helpers for secrets supplied as base64 strings.</summary>
internal static class SecretKeys
{
    public static bool TryDecode(string value, out byte[] bytes)
    {
        var buffer = new byte[value.Length];
        if (Convert.TryFromBase64String(value, buffer, out var written))
        {
            bytes = buffer[..written];
            return true;
        }

        bytes = [];
        return false;
    }
}
