namespace ApecShield.Infrastructure.Ai;

/// <summary>A request ready to send, and the pseudonym map that results will be resolved with.</summary>
internal sealed record PreparedAiRequest(
    string PseudonymMapJson,
    Func<IAiServiceClient, CancellationToken, Task<AiSubmitOutcome>> Send);
