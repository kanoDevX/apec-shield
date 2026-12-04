namespace ApecShield.Application.Features.Ai;

/// <summary>The calling teacher's AI requests today (college time zone) and when the count resets.</summary>
public sealed record AiQuotaStatus(int Used, int Limit, DateTimeOffset ResetsAt)
{
    public bool IsExceeded => Used >= Limit;
}
