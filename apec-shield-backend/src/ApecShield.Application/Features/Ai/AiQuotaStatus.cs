namespace ApecShield.Application.Features.Ai;

/// <summary>The calling teacher's AI requests today (college time zone) and when the count resets.</summary>
public sealed record AiQuotaStatus(int Used, int Limit, DateTimeOffset ResetsAt)
{
    public bool IsExceeded => Used >= Limit;

    public int Remaining => Math.Max(0, Limit - Used);

    /// <summary>Whether a request that uses <paramref name="units"/> fits into today's budget.</summary>
    public bool Allows(int units) => Used + units <= Limit;
}
