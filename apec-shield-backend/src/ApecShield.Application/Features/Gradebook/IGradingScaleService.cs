using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Gradebook;

/// <summary>Grading scales (F11). Admin creates and edits them; teachers list them to pick one for a module.</summary>
public interface IGradingScaleService
{
    Task<IReadOnlyList<GradingScaleDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<GradingScaleDto>> CreateAsync(SaveGradingScaleRequest request, CancellationToken cancellationToken);

    Task<Result<GradingScaleDto>> UpdateAsync(Guid id, SaveGradingScaleRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
