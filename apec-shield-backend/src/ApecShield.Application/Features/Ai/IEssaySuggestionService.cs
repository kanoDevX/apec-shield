using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

public interface IEssaySuggestionService
{
    Task<Result<IReadOnlyList<EssaySuggestionDto>>> ListAsync(Guid testId, Guid? questionId, CancellationToken cancellationToken);

    Task<Result<EssaySuggestionDto>> AcceptAsync(Guid suggestionId, AcceptEssaySuggestionRequest request, CancellationToken cancellationToken);
}
