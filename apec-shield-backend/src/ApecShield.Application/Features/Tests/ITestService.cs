using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Tests;

/// <summary>Tests of the current teacher's modules. Foreign or missing ids are <c>TEST_NOT_FOUND</c> (404).</summary>
public interface ITestService
{
    Task<Result<IReadOnlyList<TestDto>>> ListAsync(Guid moduleId, bool includeArchived, CancellationToken cancellationToken);

    Task<Result<TestDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> CreateAsync(Guid moduleId, SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Updates settings. Once an attempt exists only the window, a longer duration, attempts,
    /// result visibility and descriptive texts may change (<c>TEST_LOCKED_HAS_ATTEMPTS</c>).
    /// </summary>
    Task<Result<TestDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken);

    /// <summary>Validates everything; on failure <c>TEST_NOT_PUBLISHABLE</c> lists every problem.</summary>
    Task<Result<TestDto>> PublishAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> UnpublishAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> CloseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> ReopenAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TestDto>> DuplicateAsync(Guid id, DuplicateTestRequest request, CancellationToken cancellationToken);

    Task<Result<TestPreviewDto>> PreviewAsync(Guid id, CancellationToken cancellationToken);
}
