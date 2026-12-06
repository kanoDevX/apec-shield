using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Tests;

namespace ApecShield.Application.Features.Ai;

public interface ITranslatedTestService
{
    Task<Result<TestDto>> CreateAsync(Guid jobId, CreateTranslatedTestRequest request, CancellationToken cancellationToken);
}
