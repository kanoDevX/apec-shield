using System.Globalization;

namespace ApecShield.Application.Common.Notifications;

/// <summary>Builds notification payloads: identifiers and status codes only, formatted with the invariant culture.</summary>
public static class NotificationPayload
{
    public static IReadOnlyDictionary<string, string> Of(params (string Key, object Value)[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.ToDictionary(i => i.Key, i => Convert.ToString(i.Value, CultureInfo.InvariantCulture) ?? string.Empty,
            StringComparer.Ordinal);
    }
}
