namespace ApecShield.Application.Features.Admin.Overview;

/// <summary>Counts for the admin dashboard (no secrets, no personal data).</summary>
public interface IAdminOverviewService
{
    Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken);
}
