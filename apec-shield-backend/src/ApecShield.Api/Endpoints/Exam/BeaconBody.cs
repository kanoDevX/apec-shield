namespace ApecShield.Api.Endpoints.Exam;

/// <summary>Body of the page-unload beacon (sent as <c>text/plain</c> JSON by <c>navigator.sendBeacon</c>).</summary>
internal sealed record BeaconBody(Guid AttemptId, DateTimeOffset? ClientTimestamp);
