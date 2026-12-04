using System.Text.Json;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Callback body (spec §12.3), also the shape of <c>GET /v1/jobs/{jobId}</c> (where <see cref="Type"/> may be
/// missing). <see cref="Status"/> is <c>Completed</c> or <c>Failed</c>; polling may also report <c>Queued</c>/<c>Processing</c>.
/// </summary>
internal sealed record AiCallbackEnvelope(
    Guid JobId,
    string Status,
    string? Type = null,
    JsonElement? Result = null,
    AiCallbackError? Error = null,
    string? ModelUsed = null,
    long? DurationMs = null);
