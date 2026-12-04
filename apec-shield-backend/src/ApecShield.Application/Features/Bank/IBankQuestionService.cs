using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Bank;

/// <summary>Bank questions. Every edit is a new immutable version; "delete" archives.</summary>
public interface IBankQuestionService
{
    Task<Result<PagedResult<BankQuestionSummaryDto>>> SearchAsync(BankSearchRequest request, CancellationToken cancellationToken);

    Task<Result<BankQuestionDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BankQuestionDto>> CreateAsync(SaveBankQuestionRequest request, CancellationToken cancellationToken);

    Task<Result<BankQuestionDto>> UpdateAsync(Guid id, SaveBankQuestionRequest request, CancellationToken cancellationToken);

    Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BulkBankResultDto>> BulkAsync(BulkBankRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BankVersionSummaryDto>>> VersionsAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BankVersionDto>> VersionAsync(Guid id, int versionNo, CancellationToken cancellationToken);

    /// <summary>Defaults: <paramref name="toVersion"/> = current, <paramref name="fromVersion"/> = the one before it.</summary>
    Task<Result<VersionDiffDto>> DiffAsync(Guid id, int? fromVersion, int? toVersion, CancellationToken cancellationToken);

    Task<Result<BankUsageDto>> UsageAsync(Guid id, CancellationToken cancellationToken);
}
