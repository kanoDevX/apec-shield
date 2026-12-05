using System.Text.Json;
using ApecShield.Application.Common.Notifications;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>The serialised part of a <see cref="NotificationMessage"/> stored in <c>OutboxMessages.PayloadJson</c>.</summary>
internal sealed record OutboxEnvelope(IReadOnlyList<Guid> UserIds, IReadOnlyDictionary<string, string> Payload, NotificationAudience Audience)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Serialize(NotificationMessage message) =>
        JsonSerializer.Serialize(new OutboxEnvelope(message.UserIds, message.Payload, message.Audience), Json);

    public static OutboxEnvelope Deserialize(string json) =>
        JsonSerializer.Deserialize<OutboxEnvelope>(json, Json) ?? throw new JsonException("Empty outbox payload.");

    public static string PayloadJson(IReadOnlyDictionary<string, string> payload) => JsonSerializer.Serialize(payload, Json);

    public static IReadOnlyDictionary<string, string> ParsePayload(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? new Dictionary<string, string>(StringComparer.Ordinal);
}
