namespace ApecShield.Infrastructure.Ai;

/// <summary>How the AI service answered a job submission.</summary>
internal enum AiSubmitOutcome
{
    /// <summary>2xx: the AI service owns the job now.</summary>
    Accepted = 0,

    /// <summary>Unreachable, timed out, 408/429/5xx or circuit open: dispatch again later.</summary>
    Unavailable = 1,

    /// <summary>Any other 4xx: the request itself is wrong; retrying cannot help.</summary>
    Rejected = 2,
}
