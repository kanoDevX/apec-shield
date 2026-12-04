namespace ApecShield.Application.Features.Ai;

/// <summary>Daily per-teacher budget of AI requests (imports and on-demand analyses; automatic analyses are free).</summary>
public interface IAiQuota
{
    Task<AiQuotaStatus> GetAsync(Guid teacherId, CancellationToken cancellationToken);
}
